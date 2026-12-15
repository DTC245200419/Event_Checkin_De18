using Microsoft.AspNetCore.SignalR;

namespace Dashboard.Service.Hubs;

// ====== Tuần 4: SignalR — đẩy số liệu realtime tới Dashboard Client ======

// Các hàm mà SERVER gọi xuống CLIENT (hub kiểu mạnh: sai tên hàm sẽ lỗi lúc biên dịch).
public interface IDashboardClient
{
    // Toàn bộ số liệu mới nhất (gửi khi client vừa kết nối và sau mỗi sự kiện).
    Task StatsUpdated(DashboardSnapshot snapshot);

    // Một hoạt động vừa xảy ra (đăng ký / hủy / check-in).
    Task ActivityReceived(Activity activity);
}

// Hub mà trình duyệt kết nối tới tại /hubs/dashboard.
public sealed class DashboardHub : Hub<IDashboardClient>
{
    private readonly DashboardState _state;
    private readonly ILogger<DashboardHub> _logger;

    public DashboardHub(DashboardState state, ILogger<DashboardHub> logger)
    {
        _state = state;
        _logger = logger;
    }

    // Client vừa kết nối → gửi ngay số liệu hiện tại để không phải chờ sự kiện kế tiếp.
    public override async Task OnConnectedAsync()
    {
        _logger.LogInformation("Client SignalR kết nối: {ConnectionId}", Context.ConnectionId);
        await Clients.Caller.StatsUpdated(_state.Snapshot());
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.LogInformation("Client SignalR ngắt kết nối: {ConnectionId}", Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }

    // Client có thể chủ động hỏi số liệu (vd. khi bấm nút "Làm mới").
    public DashboardSnapshot GetStats() => _state.Snapshot();
}
