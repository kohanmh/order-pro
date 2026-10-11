using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminRouteStops;

public sealed record GetAdminRouteStopsQuery(int Page, int PageSize, Guid? RouteId)
    : IQuery<PaginatedResult<AdminRouteStopResponse>>;
