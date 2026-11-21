namespace OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSessions;

public sealed record SessionAdminItemResponse(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    Guid? DeviceId,
    string DeviceName,
    string ClientType,
    string Status,
    string? IpAddress,
    string? UserAgent,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? LastSeenUtc,
    DateTime ExpiresAtUtc);
