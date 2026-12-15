using System.Text.Json;
using Dashboard.Service.Hubs;
using Event.Contracts;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Dashboard.Service;

// ====== Tuần 3: Subscriber 1 — Dashboard ======
// Lắng nghe hàng đợi riêng (dashboard.queue) nối tới topic exchange theo mẫu
// "participant.#" → nhận MỌI sự kiện và cập nhật DashboardState.
// Tuần 4: sau khi cập nhật, đẩy số liệu mới tới mọi client qua SignalR.
public sealed class DashboardConsumer : BackgroundService
{
    private readonly DashboardState _state;
    private readonly IHubContext<DashboardHub, IDashboardClient> _hub;
    private readonly IConfiguration _config;
    private readonly ILogger<DashboardConsumer> _logger;

    private IConnection? _connection;
    private IChannel? _channel;

    public DashboardConsumer(
        DashboardState state,
        IHubContext<DashboardHub, IDashboardClient> hub,
        IConfiguration config,
        ILogger<DashboardConsumer> logger)
    {
        _state = state;
        _hub = hub;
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
            Activity? activity;
            try
            {
                var body = ea.Body.ToArray();
                activity = ea.RoutingKey switch
                {
                    Topology.RegisteredKey => _state.ApplyRegistered(JsonSerializer.Deserialize<ParticipantRegistered>(body)!),
                    Topology.CancelledKey => _state.ApplyCancelled(JsonSerializer.Deserialize<ParticipantCancelled>(body)!),
                    Topology.CheckedInKey => _state.ApplyCheckedIn(JsonSerializer.Deserialize<ParticipantCheckedIn>(body)!),
                    _ => null
                };

                if (activity is null)
                    _logger.LogWarning("Bỏ qua routing key lạ: {Key}", ea.RoutingKey);
                else
                    _logger.LogInformation("Dashboard xử lý '{Key}'.", ea.RoutingKey);

                // Đã cập nhật trạng thái → xác nhận message với RabbitMQ.
                await _channel!.BasicAckAsync(ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi xử lý message trong Dashboard.");
                // Không requeue để tránh lặp vô hạn (Tuần 7 sẽ thêm dead-letter).
                await _channel!.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            // Tuần 4: đẩy realtime qua SignalR. Lỗi ở bước này không làm mất số liệu
            // (đã lưu trong DashboardState), client vẫn lấy lại được qua /stats.
            if (activity is not null) await PushRealtimeAsync(activity);
        };

        await _channel.BasicConsumeAsync(Topology.DashboardQueue, autoAck: false, consumer: consumer);
        _logger.LogInformation("Dashboard đang lắng nghe hàng đợi '{Queue}'...", Topology.DashboardQueue);

        // Giữ dịch vụ sống cho tới khi bị dừng.
        try { await Task.Delay(Timeout.Infinite, stoppingToken); }
        catch (OperationCanceledException) { /* đang tắt dịch vụ */ }
    }

    // Gửi hoạt động mới + toàn bộ số liệu tới MỌI client đang kết nối hub.
    private async Task PushRealtimeAsync(Activity activity)
    {
        try
        {
            await _hub.Clients.All.ActivityReceived(activity);
            await _hub.Clients.All.StatsUpdated(_state.Snapshot());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không đẩy được cập nhật SignalR.");
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
        await base.StopAsync(cancellationToken);
    }
}
