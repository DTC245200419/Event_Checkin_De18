namespace Event.Contracts;

// ====== Tuần 3: Hợp đồng dữ liệu của các sự kiện (message) ======
// Đây là payload được tuần tự hóa thành JSON rồi publish lên RabbitMQ.
// Mọi subscriber deserialize về đúng kiểu dựa trên routing key.

// Thông tin nền chung cho mọi sự kiện về người tham dự.
public abstract record ParticipantEvent
{
    public Guid RegistrationId { get; init; }
    public int EventId { get; init; }
    public string EventName { get; init; } = "";
    public string ParticipantName { get; init; } = "";
    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;
}

// Đã đăng ký tham dự thành công (kèm mã đăng ký).
public sealed record ParticipantRegistered : ParticipantEvent
{
    public string Code { get; init; } = "";
}

// Đã hủy đăng ký.
public sealed record ParticipantCancelled : ParticipantEvent;

// Đã check-in tại sự kiện.
public sealed record ParticipantCheckedIn : ParticipantEvent;
