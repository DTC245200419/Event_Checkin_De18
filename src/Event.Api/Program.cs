using Event.Api.Data;
using Event.Api.Dtos;
using Event.Api.Messaging;
using Event.Api.Models;
using Event.Contracts;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ====== Tuần 2: EF Core + SQLite ======
// Chuỗi kết nối lấy từ appsettings.json (mục ConnectionStrings:Default).
var connectionString = builder.Configuration.GetConnectionString("Default")
                       ?? "Data Source=events.db";
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));

// ====== Swagger / OpenAPI ======
// OpenAPI built-in của .NET 10 sinh tài liệu tại /openapi/v1.json.
builder.Services.AddOpenApi();

// ====== Tuần 3: Publisher RabbitMQ ======
// Singleton giữ 1 kết nối dùng lại; publish sự kiện sau mỗi thao tác ghi.
builder.Services.AddSingleton<IEventPublisher, RabbitMqEventPublisher>();

var app = builder.Build();

// Tạo database + seed dữ liệu khi khởi động (EnsureCreated — không cần migration).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

// Phơi tài liệu OpenAPI và giao diện Swagger UI (tại /swagger).
app.MapOpenApi();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/v1.json", "Event Check-in API v1");
    options.RoutePrefix = "swagger";
});

// Endpoint kiểm tra dịch vụ còn sống hay không.
app.MapGet("/", () => Results.Ok(new { service = "Event.Api", status = "running" }));

// 1) Tra cứu danh sách sự kiện kèm số chỗ còn lại (đọc từ database).
app.MapGet("/events", async (AppDbContext db) =>
{
    var events = await db.Events
        .OrderBy(e => e.Id)
        .Select(e => new EventDto(
            e.Id, e.Name, e.Description, e.Capacity,
            e.Registrations.Count(r => r.Status == "registered"),
            e.Capacity - e.Registrations.Count(r => r.Status == "registered")))
        .ToListAsync();
    return Results.Ok(events);
});

// 2) Xem chi tiết một sự kiện.
app.MapGet("/events/{id:int}", async (int id, AppDbContext db) =>
{
    var ev = await db.Events
        .Where(e => e.Id == id)
        .Select(e => new EventDto(
            e.Id, e.Name, e.Description, e.Capacity,
            e.Registrations.Count(r => r.Status == "registered"),
            e.Capacity - e.Registrations.Count(r => r.Status == "registered")))
        .FirstOrDefaultAsync();

    return ev is not null
        ? Results.Ok(ev)
        : Results.NotFound(new ApiError("EVENT_NOT_FOUND", "Không tìm thấy sự kiện."));
});

// 3) Đăng ký tham dự + sinh mã đăng ký, lưu vào database.
app.MapPost("/events/{id:int}/registrations", async (int id, CreateRegistrationRequest request, AppDbContext db, IEventPublisher publisher) =>
{
    var ev = await db.Events.FindAsync(id);
    if (ev is null)
        return Results.NotFound(new ApiError("EVENT_NOT_FOUND", "Không tìm thấy sự kiện."));

    if (string.IsNullOrWhiteSpace(request.ParticipantName))
        return Results.BadRequest(new ApiError("INVALID_REGISTRATION", "Thiếu tên người tham dự."));

    // Kiểm tra sức chứa còn lại (chỉ đếm các đăng ký đang hiệu lực).
    var active = await db.Registrations.CountAsync(r => r.EventId == id && r.Status == "registered");
    if (active >= ev.Capacity)
        return Results.Conflict(new ApiError("EVENT_FULL", "Sự kiện đã hết chỗ."));

    var registration = new Registration
    {
        Id = Guid.NewGuid(),
        EventId = id,
        ParticipantName = request.ParticipantName.Trim(),
        Email = request.Email?.Trim() ?? "",
        Code = GenerateCode(),
        Status = "registered",
        CheckedIn = false,
        RegisteredAt = DateTimeOffset.UtcNow
    };
    db.Registrations.Add(registration);
    await db.SaveChangesAsync();

    // Tuần 3: phát sự kiện "đã đăng ký" lên RabbitMQ cho các subscriber xử lý.
    await publisher.PublishAsync(Topology.RegisteredKey, new ParticipantRegistered
    {
        RegistrationId = registration.Id,
        EventId = ev.Id,
        EventName = ev.Name,
        ParticipantName = registration.ParticipantName,
        Code = registration.Code
    });

    return Results.Created($"/registrations/{registration.Id}", ToDto(registration));
});

// 4) Hủy đăng ký.
app.MapDelete("/registrations/{id:guid}", async (Guid id, AppDbContext db, IEventPublisher publisher) =>
{
    var reg = await db.Registrations.FindAsync(id);
    if (reg is null)
        return Results.NotFound(new ApiError("REGISTRATION_NOT_FOUND", "Không tìm thấy đăng ký."));

    if (reg.Status == "cancelled")
        return Results.BadRequest(new ApiError("ALREADY_CANCELLED", "Đăng ký đã bị hủy trước đó."));

    reg.Status = "cancelled";
    await db.SaveChangesAsync();

    // Tuần 3: phát sự kiện "đã hủy" lên RabbitMQ.
    var ev = await db.Events.FindAsync(reg.EventId);
    await publisher.PublishAsync(Topology.CancelledKey, new ParticipantCancelled
    {
        RegistrationId = reg.Id,
        EventId = reg.EventId,
        EventName = ev?.Name ?? "",
        ParticipantName = reg.ParticipantName
    });

    return Results.NoContent();
});

// 5) Check-in bằng đăng ký + ngăn check-in trùng lặp.
app.MapPost("/registrations/{id:guid}/checkin", async (Guid id, AppDbContext db, IEventPublisher publisher) =>
{
    var reg = await db.Registrations.FindAsync(id);
    if (reg is null)
        return Results.NotFound(new ApiError("REGISTRATION_NOT_FOUND", "Không tìm thấy đăng ký."));

    if (reg.Status == "cancelled")
        return Results.BadRequest(new ApiError("REGISTRATION_CANCELLED", "Đăng ký đã bị hủy, không thể check-in."));

    if (reg.CheckedIn)
        return Results.Conflict(new ApiError("ALREADY_CHECKED_IN", "Người tham dự đã check-in rồi."));

    reg.CheckedIn = true;
    reg.CheckedInAt = DateTimeOffset.UtcNow;
    await db.SaveChangesAsync();

    // Tuần 3: phát sự kiện "đã check-in" lên RabbitMQ.
    var ev = await db.Events.FindAsync(reg.EventId);
    await publisher.PublishAsync(Topology.CheckedInKey, new ParticipantCheckedIn
    {
        RegistrationId = reg.Id,
        EventId = reg.EventId,
        EventName = ev?.Name ?? "",
        ParticipantName = reg.ParticipantName
    });

    return Results.Ok(ToDto(reg));
});

// 6) Tra cứu danh sách người tham dự + trạng thái check-in của một sự kiện.
app.MapGet("/events/{id:int}/registrations", async (int id, AppDbContext db) =>
{
    if (!await db.Events.AnyAsync(e => e.Id == id))
        return Results.NotFound(new ApiError("EVENT_NOT_FOUND", "Không tìm thấy sự kiện."));

    // Lưu ý: SQLite không ORDER BY được kiểu DateTimeOffset, nên lấy dữ liệu
    // về rồi sắp xếp theo thời gian đăng ký ở phía client.
    var list = await db.Registrations
        .Where(r => r.EventId == id)
        .Select(r => new RegistrationDto(
            r.Id, r.EventId, r.ParticipantName, r.Email, r.Code,
            r.Status, r.CheckedIn, r.RegisteredAt, r.CheckedInAt))
        .ToListAsync();

    var ordered = list.OrderBy(r => r.RegisteredAt).ToList();
    return Results.Ok(ordered);
});

app.Run();


// ====== Hàm hỗ trợ ======

// Sinh mã đăng ký ngắn gọn, duy nhất.
static string GenerateCode() => "REG-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

// Ánh xạ thực thể Registration -> RegistrationDto trả về cho client.
static RegistrationDto ToDto(Registration r) =>
    new(r.Id, r.EventId, r.ParticipantName, r.Email, r.Code, r.Status, r.CheckedIn, r.RegisteredAt, r.CheckedInAt);
