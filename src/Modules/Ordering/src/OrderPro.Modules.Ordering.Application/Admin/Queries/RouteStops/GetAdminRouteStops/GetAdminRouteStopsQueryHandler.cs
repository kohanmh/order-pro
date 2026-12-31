using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.RouteStops.GetAdminRouteStops;

internal sealed class GetAdminRouteStopsQueryHandler(IAdminQueryRepository repository)
    : IQueryHandler<GetAdminRouteStopsQuery, PaginatedResult<AdminRouteStopResponse>>
{
    public async Task<Result<PaginatedResult<AdminRouteStopResponse>>> Handle(
        GetAdminRouteStopsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        Guid? routeId = request.RouteId is Guid id && id != Guid.Empty ? id : null;
        string? search = term.Length == 0 ? null : term;
        string[] matchedStatuses = search is null ? [] : OrderingStatusDisplay.RouteStopStatusesMatching(search);
        bool hasStatusMatch = matchedStatuses.Length > 0;

        (int totalCount, IReadOnlyList<StopListRow> rows) = await repository.GetAdminRouteStopsAsync(routeId, search, hasStatusMatch, matchedStatuses, page, pageSize, cancellationToken);

        List<AdminRouteStopResponse> items =
        [
            .. rows.Select(row => new AdminRouteStopResponse(
                row.Id,
                new AdminRouteStopRouteRef(row.RouteId, row.RouteName),
                new AdminRouteStopOrderRef(row.OrderId, row.Customer),
                OrderingStatusDisplay.RouteStop(row.Status),
                row.RecipientName,
                row.HasPhoto,
                row.HasSignature))
        ];

        return new PaginatedResult<AdminRouteStopResponse>(items, page, pageSize, totalCount);
    }

    internal sealed record StopListRow(
        Guid Id,
        Guid RouteId,
        string RouteName,
        Guid OrderId,
        string Customer,
        string Status,
        string RecipientName,
        bool HasPhoto,
        bool HasSignature);
}
