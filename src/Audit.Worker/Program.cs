using Audit.Worker;

var builder = Host.CreateApplicationBuilder(args);

// Đăng ký worker lắng nghe RabbitMQ.
builder.Services.AddHostedService<AuditConsumer>();

var host = builder.Build();
host.Run();
