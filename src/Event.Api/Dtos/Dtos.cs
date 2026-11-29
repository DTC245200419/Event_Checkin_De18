namespace Event.Api.Dtos;

// ====== DTO: hợp đồng dữ liệu đi ra/vào qua API (tách khỏi thực thể database) ======

public sealed record EventDto(
    int Id,
    string Name,
    string Description,
    int Capacity,
    int Registered,
    int Remaining);

public sealed record CreateRegistrationRequest(string ParticipantName, string? Email);

public sealed record RegistrationDto(
    Guid Id,
    int EventId,
    string ParticipantName,
    string Email,
    string Code,
    string Status,
    bool CheckedIn,
    DateTimeOffset RegisteredAt,
    DateTimeOffset? CheckedInAt);

public sealed record ApiError(string Code, string Message);
