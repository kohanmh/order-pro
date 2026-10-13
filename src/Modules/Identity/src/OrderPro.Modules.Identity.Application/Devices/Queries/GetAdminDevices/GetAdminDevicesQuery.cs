using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevices;

public sealed record GetAdminDevicesQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<DeviceAdminItemResponse>>;

public sealed record DeviceAdminItemResponse(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    string DeviceId,
    string DeviceName,
    string? IpAddress,
    bool IsActive,
    bool IsApproved,
    DateTime LastSeen,
    DateTime CreatedAt);
