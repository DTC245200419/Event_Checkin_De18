using Dashboard.Service;

var builder = WebApplication.CreateBuilder(args);

// Trạng thái gom số liệu (singleton) + worker lắng nghe RabbitMQ.
builder.Services.AddSingleton<DashboardState>();
builder.Services.AddHostedService<DashboardConsumer>();

var app = builder.Build();

// Kiểm tra dịch vụ còn sống.
app.MapGet("/", () => Results.Ok(new { service = "Dashboard.Service", status = "running" }));

// Số liệu tổng hợp hiện tại (Tuần 4 sẽ đẩy realtime qua SignalR).
app.MapGet("/stats", (DashboardState state) => Results.Ok(state.Snapshot()));

app.Run();
