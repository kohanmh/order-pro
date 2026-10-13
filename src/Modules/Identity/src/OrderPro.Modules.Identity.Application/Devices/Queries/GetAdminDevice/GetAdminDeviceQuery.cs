using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevice;

public sealed record GetAdminDeviceQuery(Guid Id) : IQuery<DeviceAdminResponse>;

public sealed record DeviceAdminResponse(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    string DeviceId,
    string DeviceName,
    string? IpAddress,
    string UserAgent,
    bool IsActive,
    bool IsApproved,
    DateTime? ApprovalRequestedAt,
    DateTime? ApprovedAt,
    DateTime CreatedAt,
    DateTime LastSeen);
