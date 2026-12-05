namespace Event.Contracts;

// ====== Tuần 3: Khai báo "topology" của hệ thống message ======
// Tập trung mọi tên exchange / routing key / queue về một chỗ để
// publisher và các subscriber không bị lệch nhau (sai tên là mất message).
public static class Topology
{
    // Một TOPIC exchange duy nhất cho toàn hệ thống.
    // Topic exchange định tuyến message theo "routing key" khớp mẫu.
    public const string Exchange = "event.exchange";

    // Routing key của 3 loại sự kiện, dạng "participant.<hành_động>".
    public const string RegisteredKey = "participant.registered";
    public const string CancelledKey = "participant.cancelled";
    public const string CheckedInKey = "participant.checkedin";

    // Mẫu để subscriber nhận TẤT CẢ sự kiện participant.*
    // ('#' trong topic exchange khớp 0 hoặc nhiều từ).
    public const string AllParticipants = "participant.#";

    // Mỗi subscriber có HÀNG ĐỢI RIÊNG → cùng một sự kiện được gửi tới
    // cả hai (mô hình publish/subscribe quảng bá), xử lý độc lập.
    public const string DashboardQueue = "dashboard.queue";
    public const string AuditQueue = "audit.queue";
}
