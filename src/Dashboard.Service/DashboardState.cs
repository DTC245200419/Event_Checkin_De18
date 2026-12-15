using Event.Contracts;

namespace Dashboard.Service;

// Số liệu của một sự kiện (gửi cho client qua /stats và SignalR).
public sealed record EventStats(int EventId, string Name, int Registered, int Cancelled, int CheckedIn, int Attending);

// Một dòng hoạt động vừa xảy ra (đăng ký / hủy / check-in).
public sealed record Activity(string Type, int EventId, string EventName, string ParticipantName, DateTimeOffset At, string Text);

// Ảnh chụp toàn bộ bảng điều khiển tại một thời điểm.
public sealed record DashboardSnapshot(IReadOnlyList<EventStats> Events, IReadOnlyList<Activity> Recent);

// Trạng thái bảng điều khiển: tổng hợp số liệu từ các sự kiện nhận được.
// Dùng khóa (lock) vì nhiều message có thể tới đồng thời.
public sealed class DashboardState
{
    private readonly object _lock = new();
    private readonly Dictionary<int, Counter> _events = new();
    private readonly LinkedList<Activity> _recent = new(); // tối đa 20 hoạt động gần nhất

    private sealed class Counter
    {
        public string EventName = "";
        public int Registered;
        public int Cancelled;
        public int CheckedIn;
    }

    // Mỗi hàm Apply trả về hoạt động vừa ghi nhận để Tuần 4 đẩy realtime qua SignalR.
    public Activity ApplyRegistered(ParticipantRegistered m) =>
        Mutate(m, "registered", c => c.Registered++,
            $"➕ {m.ParticipantName} đăng ký \"{m.EventName}\" (mã {m.Code})");

    public Activity ApplyCancelled(ParticipantCancelled m) =>
        Mutate(m, "cancelled", c => c.Cancelled++,
            $"➖ {m.ParticipantName} hủy \"{m.EventName}\"");

    public Activity ApplyCheckedIn(ParticipantCheckedIn m) =>
        Mutate(m, "checkedin", c => c.CheckedIn++,
            $"✅ {m.ParticipantName} check-in \"{m.EventName}\"");

    private Activity Mutate(ParticipantEvent m, string type, Action<Counter> apply, string text)
    {
        lock (_lock)
        {
            if (!_events.TryGetValue(m.EventId, out var c))
            {
                c = new Counter { EventName = m.EventName };
                _events[m.EventId] = c;
            }
            if (!string.IsNullOrEmpty(m.EventName)) c.EventName = m.EventName;

            apply(c);

            var activity = new Activity(type, m.EventId, m.EventName, m.ParticipantName, m.OccurredAt, text);
            _recent.AddFirst(activity);
            while (_recent.Count > 20) _recent.RemoveLast();
            return activity;
        }
    }

    // Ảnh chụp trạng thái hiện tại (dùng cho /stats và gửi qua SignalR).
    public DashboardSnapshot Snapshot()
    {
        lock (_lock)
        {
            var events = _events
                .OrderBy(kv => kv.Key)
                .Select(kv => new EventStats(
                    kv.Key,
                    kv.Value.EventName,
                    kv.Value.Registered,
                    kv.Value.Cancelled,
                    kv.Value.CheckedIn,
                    kv.Value.Registered - kv.Value.Cancelled))
                .ToList();
            return new DashboardSnapshot(events, _recent.ToList());
        }
    }
}
