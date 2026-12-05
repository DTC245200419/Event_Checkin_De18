using System.Text.Json;
using Event.Contracts;
using RabbitMQ.Client;

namespace Event.Api.Messaging;

// ====== Tuần 3: Publisher gửi sự kiện lên RabbitMQ (topic exchange) ======
// Đăng ký dạng singleton: mở 1 kết nối + 1 channel dùng lại cho mọi lần publish.
// Khai báo exchange một lần (idempotent) ngay lần publish đầu tiên.
public sealed class RabbitMqEventPublisher : IEventPublisher, IAsyncDisposable
{
    private readonly string _host;
    private readonly ILogger<RabbitMqEventPublisher> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private IConnection? _connection;
    private IChannel? _channel;

    public RabbitMqEventPublisher(IConfiguration config, ILogger<RabbitMqEventPublisher> logger)
    {
        // Host lấy từ cấu hình RabbitMq:Host (đặt qua biến môi trường RabbitMq__Host
        // trong docker-compose); mặc định "localhost".
        _host = config["RabbitMq:Host"] ?? "localhost";
        _logger = logger;
    }

    // Đảm bảo đã có channel mở + exchange đã khai báo (có thử lại khi broker chưa sẵn sàng).
    private async Task EnsureChannelAsync(CancellationToken ct)
    {
        if (_channel is { IsOpen: true }) return;

        await _gate.WaitAsync(ct);
        try
        {
            if (_channel is { IsOpen: true }) return;

            var factory = new ConnectionFactory { HostName = _host };
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    _connection = await factory.CreateConnectionAsync(ct);
                    _channel = await _connection.CreateChannelAsync(cancellationToken: ct);
                    await _channel.ExchangeDeclareAsync(
                        Topology.Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);
                    _logger.LogInformation(
                        "Đã kết nối RabbitMQ ({Host}) và khai báo topic exchange '{Exchange}'.",
                        _host, Topology.Exchange);
                    return;
                }
                catch (Exception ex) when (attempt < 10)
                {
                    _logger.LogWarning(
                        "Chưa kết nối được RabbitMQ (lần {Attempt}): {Message}. Thử lại sau 3s...",
                        attempt, ex.Message);
                    await Task.Delay(TimeSpan.FromSeconds(3), ct);
                }
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task PublishAsync(string routingKey, object message, CancellationToken ct = default)
    {
        await EnsureChannelAsync(ct);

        var body = JsonSerializer.SerializeToUtf8Bytes(message, message.GetType());
        var props = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent // message bền vững (survive broker restart)
        };

        await _channel!.BasicPublishAsync(
            exchange: Topology.Exchange,
            routingKey: routingKey,
            mandatory: false,
            basicProperties: props,
            body: body,
            cancellationToken: ct);

        _logger.LogInformation("Đã publish sự kiện với routing key '{RoutingKey}'.", routingKey);
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
        _gate.Dispose();
    }
}
