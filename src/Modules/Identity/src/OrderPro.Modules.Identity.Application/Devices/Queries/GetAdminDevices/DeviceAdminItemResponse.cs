namespace OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevices;

public sealed record DeviceAdminItemResponse(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    string DeviceId,
    string DeviceName,
    string Application,
    string? IpAddress,
    bool IsActive,
    bool IsApproved,
    DateTime LastSeen,
    DateTime CreatedAt);
