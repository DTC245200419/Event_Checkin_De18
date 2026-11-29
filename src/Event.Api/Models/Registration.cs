namespace Event.Api.Models;

// Thực thể Đăng ký — ánh xạ thành bảng "Registrations" trong SQLite.
public sealed class Registration
{
    public Guid Id { get; set; }
    public int EventId { get; set; }

    // Navigation ngược về sự kiện (khóa ngoại EventId).
    public EventItem? Event { get; set; }

    public string ParticipantName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Code { get; set; } = "";
    public string Status { get; set; } = "registered"; // registered | cancelled
    public bool CheckedIn { get; set; }
    public DateTimeOffset RegisteredAt { get; set; }
    public DateTimeOffset? CheckedInAt { get; set; }
}
