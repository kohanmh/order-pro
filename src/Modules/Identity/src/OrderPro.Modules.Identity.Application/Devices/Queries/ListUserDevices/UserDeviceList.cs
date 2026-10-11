namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListUserDevices;

public sealed record UserDeviceList(IReadOnlyList<UserDeviceItem> Devices, int ApprovedCount, int MaxActiveDevices, bool HasPending);

public sealed record UserDeviceItem(
    Guid Id,
    string DeviceId,
    string DeviceName,
    string? IpAddress,
    bool IsActive,
    bool IsApproved,
    DateTime? ApprovedAt,
    DateTime LastSeen);