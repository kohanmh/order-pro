using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.RouteStops.GetAdminRouteStops;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<(int totalCount, IReadOnlyList<GetAdminRouteStopsQueryHandler.StopListRow> rows)> GetAdminRouteStopsAsync(Guid? routeId, string? search, bool hasStatusMatch, string[] matchedStatuses, int page, int pageSize, CancellationToken cancellationToken);
}
