using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListMobileDevices;

public sealed record MobileDeviceListResponse(
    IReadOnlyList<MobileDeviceResponse> Items,
    int ActiveCount,
    int MaxActiveDevices,
    Guid? AllowedDeviceId);

public sealed record MobileDeviceResponse(
    Guid Id,
    Guid InstallationId,
    string? DeviceName,
    string Platform,
    bool IsActive,
    bool IsAllowed,
    bool IsCurrent,
    DateTime RegisteredAtUtc,
    DateTime? LastSeenAtUtc);
