using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevices;

public sealed record GetAdminDevicesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    Guid? UserId = null) : IQuery<PaginatedResult<DeviceAdminItemResponse>>;
