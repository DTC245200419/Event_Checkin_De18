using Event.Contracts;

namespace Dashboard.Service;

// Trạng thái bảng điều khiển: tổng hợp số liệu từ các sự kiện nhận được.
// Dùng khóa (lock) vì nhiều message có thể tới đồng thời.
public sealed class DashboardState
{
    private readonly object _lock = new();
    private readonly Dictionary<int, Counter> _events = new();
    private readonly LinkedList<string> _recent = new(); // tối đa 20 hoạt động gần nhất

    private sealed class Counter
    {
        public string EventName = "";
        public int Registered;
        public int Cancelled;
        public int CheckedIn;
    }

    public void ApplyRegistered(ParticipantRegistered m) =>
        Mutate(m.EventId, m.EventName, c => c.Registered++, m.OccurredAt,
            $"➕ {m.ParticipantName} đăng ký \"{m.EventName}\" (mã {m.Code})");

    public void ApplyCancelled(ParticipantCancelled m) =>
        Mutate(m.EventId, m.EventName, c => c.Cancelled++, m.OccurredAt,
            $"➖ {m.ParticipantName} hủy \"{m.EventName}\"");

    public void ApplyCheckedIn(ParticipantCheckedIn m) =>
        Mutate(m.EventId, m.EventName, c => c.CheckedIn++, m.OccurredAt,
            $"✅ {m.ParticipantName} check-in \"{m.EventName}\"");

    private void Mutate(int eventId, string eventName, Action<Counter> apply, DateTimeOffset at, string line)
    {
        lock (_lock)
        {
            if (!_events.TryGetValue(eventId, out var c))
            {
                c = new Counter { EventName = eventName };
                _events[eventId] = c;
            }
            if (!string.IsNullOrEmpty(eventName)) c.EventName = eventName;

            apply(c);

            _recent.AddFirst($"{at.LocalDateTime:HH:mm:ss}  {line}");
            while (_recent.Count > 20) _recent.RemoveLast();
        }
    }

    // Ảnh chụp trạng thái hiện tại để trả về qua endpoint /stats.
    public object Snapshot()
    {
        lock (_lock)
        {
            return new
            {
                events = _events
                    .OrderBy(kv => kv.Key)
                    .Select(kv => new
                    {
                        eventId = kv.Key,
                        name = kv.Value.EventName,
                        registered = kv.Value.Registered,
                        cancelled = kv.Value.Cancelled,
                        checkedIn = kv.Value.CheckedIn,
                        attending = kv.Value.Registered - kv.Value.Cancelled
                    })
                    .ToList(),
                recent = _recent.ToList()
            };
        }
    }
}
