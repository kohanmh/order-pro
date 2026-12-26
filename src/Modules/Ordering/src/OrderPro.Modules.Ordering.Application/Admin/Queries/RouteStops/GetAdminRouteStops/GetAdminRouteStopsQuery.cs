using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.RouteStops.GetAdminRouteStops;

public sealed record GetAdminRouteStopsQuery(
    int Page,
    int PageSize,
    Guid? RouteId,
    string SearchTerm = "")
    : IQuery<PaginatedResult<AdminRouteStopResponse>>;
