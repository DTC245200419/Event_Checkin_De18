using Dashboard.Service;
using Dashboard.Service.Hubs;

var builder = WebApplication.CreateBuilder(args);

// Trạng thái gom số liệu (singleton) + worker lắng nghe RabbitMQ.
builder.Services.AddSingleton<DashboardState>();
builder.Services.AddHostedService<DashboardConsumer>();

// Tuần 4: SignalR để đẩy số liệu realtime xuống trình duyệt.
builder.Services.AddSignalR();

var app = builder.Build();

// Phục vụ file tĩnh trong wwwroot (trang thử hub: /hub-test.html).
app.UseStaticFiles();

// Kiểm tra dịch vụ còn sống.
app.MapGet("/", () => Results.Ok(new
{
    service = "Dashboard.Service",
    status = "running",
    hub = "/hubs/dashboard",
    testPage = "/hub-test.html"
}));

// Số liệu tổng hợp hiện tại (lấy 1 lần qua HTTP).
app.MapGet("/stats", (DashboardState state) => Results.Ok(state.Snapshot()));

// Hub SignalR: client kết nối tới đây để nhận cập nhật realtime.
app.MapHub<DashboardHub>("/hubs/dashboard");

app.Run();
