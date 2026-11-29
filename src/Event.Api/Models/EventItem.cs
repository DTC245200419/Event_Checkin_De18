namespace Event.Api.Models;

// Thực thể Sự kiện — ánh xạ thành bảng "Events" trong SQLite.
public sealed class EventItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int Capacity { get; set; }

    // Navigation: danh sách đăng ký thuộc sự kiện này (quan hệ 1-nhiều).
    public List<Registration> Registrations { get; set; } = new();
}
