using System.Text.Json;
using Event.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Dashboard.Service;

// ====== Tuần 3: Subscriber 1 — Dashboard ======
// Lắng nghe hàng đợi riêng (dashboard.queue) nối tới topic exchange theo mẫu
// "participant.#" → nhận MỌI sự kiện và cập nhật DashboardState.
public sealed class DashboardConsumer : BackgroundService
{
    private readonly DashboardState _state;
    private readonly IConfiguration _config;
    private readonly ILogger<DashboardConsumer> _logger;

    private IConnection? _connection;
    private IChannel? _channel;

    public DashboardConsumer(DashboardState state, IConfiguration config, ILogger<DashboardConsumer> logger)
    {
        _state = state;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var host = _config["RabbitMq:Host"] ?? "localhost";
        var factory = new ConnectionFactory { HostName = host };

        // Thử kết nối lại cho tới khi broker sẵn sàng.
        while (_channel is null && !stoppingToken.IsCancellationRequested)
        {
            try
            {
                _connection = await factory.CreateConnectionAsync(stoppingToken);
                _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Dashboard chưa kết nối được RabbitMQ: {Message}. Thử lại sau 3s...", ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
        if (_channel is null) return;

        // Khai báo exchange + hàng đợi riêng + ràng buộc theo mẫu participant.#
        await _channel.ExchangeDeclareAsync(Topology.Exchange, ExchangeType.Topic, durable: true, cancellationToken: stoppingToken);
        await _channel.QueueDeclareAsync(Topology.DashboardQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);
        await _channel.QueueBindAsync(Topology.DashboardQueue, Topology.Exchange, Topology.AllParticipants, cancellationToken: stoppingToken);

        // Mỗi lần chỉ nhận 1 message chưa ack (phân phối công bằng).
        await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var body = ea.Body.ToArray();
                switch (ea.RoutingKey)
                {
                    case Topology.RegisteredKey:
                        _state.ApplyRegistered(JsonSerializer.Deserialize<ParticipantRegistered>(body)!);
                        break;
                    case Topology.CancelledKey:
                        _state.ApplyCancelled(JsonSerializer.Deserialize<ParticipantCancelled>(body)!);
                        break;
                    case Topology.CheckedInKey:
                        _state.ApplyCheckedIn(JsonSerializer.Deserialize<ParticipantCheckedIn>(body)!);
                        break;
                    default:
                        _logger.LogWarning("Bỏ qua routing key lạ: {Key}", ea.RoutingKey);
                        break;
                }
                _logger.LogInformation("Dashboard xử lý '{Key}'.", ea.RoutingKey);
                await _channel!.BasicAckAsync(ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi xử lý message trong Dashboard.");
                // Không requeue để tránh lặp vô hạn (Tuần 5 sẽ thêm dead-letter).
                await _channel!.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            }
        };

        await _channel.BasicConsumeAsync(Topology.DashboardQueue, autoAck: false, consumer: consumer);
        _logger.LogInformation("Dashboard đang lắng nghe hàng đợi '{Queue}'...", Topology.DashboardQueue);

        // Giữ dịch vụ sống cho tới khi bị dừng.
        try { await Task.Delay(Timeout.Infinite, stoppingToken); }
        catch (OperationCanceledException) { /* đang tắt dịch vụ */ }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
        await base.StopAsync(cancellationToken);
    }
}
