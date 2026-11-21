using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListUserDevices;

public sealed record UserDeviceList(
    IReadOnlyList<UserDeviceItem> Devices,
    int ActiveCount,
    int MaxActiveDevices,
    Guid? AllowedDeviceId);

public sealed record UserDeviceItem(
    Guid Id,
    Guid InstallationId,
    string? DeviceName,
    DevicePlatform Platform,
    bool IsActive,
    bool IsAllowed,
    DateTime RegisteredAt,
    DateTime? LastSeenAt);
