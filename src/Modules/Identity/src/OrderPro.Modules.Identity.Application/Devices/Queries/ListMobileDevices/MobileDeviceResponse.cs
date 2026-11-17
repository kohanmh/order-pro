namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListMobileDevices;

public sealed record MobileDeviceListResponse(
    IReadOnlyList<MobileDeviceResponse> Items,
    int ApprovedCount,
    int MaxActiveDevices,
    bool HasPending);

public sealed record MobileDeviceResponse(
    Guid Id,
    string DeviceId,
    string DeviceName,
    string Application,
    string? IpAddress,
    bool IsActive,
    bool IsApproved,
    bool IsCurrent,
    DateTime CreatedAtUtc,
    DateTime LastSeenAtUtc);
