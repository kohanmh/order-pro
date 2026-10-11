namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListMobileDevices;

public sealed record MobileDeviceResponse(
    Guid Id,
    string DeviceName,
    bool IsActive,
    bool IsApproved,
    bool IsCurrent,
    DateTime LastSeenAtUtc);
