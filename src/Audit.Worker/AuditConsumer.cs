using System.Text;
using Event.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Audit.Worker;

// ====== Tuần 3: Subscriber 2 — Audit Worker ======
// Hoàn toàn độc lập với Dashboard: có hàng đợi riêng (audit.queue) cùng nối
// tới topic exchange theo "participant.#". Chứng minh mô hình pub/sub:
// cùng một sự kiện được GỬI TỚI CẢ HAI subscriber và xử lý riêng rẽ.
public sealed class AuditConsumer : BackgroundService
{
    private readonly IConfiguration _config;
    private readonly ILogger<AuditConsumer> _logger;

    private IConnection? _connection;
    private IChannel? _channel;

    public AuditConsumer(IConfiguration config, ILogger<AuditConsumer> logger)
    {
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var host = _config["RabbitMq:Host"] ?? "localhost";
        var factory = new ConnectionFactory { HostName = host };

        while (_channel is null && !stoppingToken.IsCancellationRequested)
        {
            try
            {
                _connection = await factory.CreateConnectionAsync(stoppingToken);
                _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Audit chưa kết nối được RabbitMQ: {Message}. Thử lại sau 3s...", ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
        if (_channel is null) return;

        await _channel.ExchangeDeclareAsync(Topology.Exchange, ExchangeType.Topic, durable: true, cancellationToken: stoppingToken);
        await _channel.QueueDeclareAsync(Topology.AuditQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);
        await _channel.QueueBindAsync(Topology.AuditQueue, Topology.Exchange, Topology.AllParticipants, cancellationToken: stoppingToken);
        await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var payload = Encoding.UTF8.GetString(ea.Body.ToArray());
            // Ghi một dòng nhật ký kiểm toán bất biến cho mỗi sự kiện.
            _logger.LogInformation("AUDIT | {Time:yyyy-MM-dd HH:mm:ss} | {Key} | {Payload}",
                DateTimeOffset.Now, ea.RoutingKey, payload);
            await _channel!.BasicAckAsync(ea.DeliveryTag, multiple: false);
        };

        await _channel.BasicConsumeAsync(Topology.AuditQueue, autoAck: false, consumer: consumer);
        _logger.LogInformation("Audit Worker đang lắng nghe hàng đợi '{Queue}'...", Topology.AuditQueue);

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
