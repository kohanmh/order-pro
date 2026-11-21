namespace OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevices;

public sealed record DeviceAdminItemResponse(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    Guid InstallationId,
    string? DeviceName,
    string Platform,
    string ClientApp,
    string? DeviceModel,
    bool IsActive,
    DateTime? LastSeenAt,
    DateTime RegisteredAt);
