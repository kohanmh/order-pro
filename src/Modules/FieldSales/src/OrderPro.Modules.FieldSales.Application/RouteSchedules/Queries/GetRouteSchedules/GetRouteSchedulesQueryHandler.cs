using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedules;

internal sealed class GetRouteSchedulesQueryHandler(
    IRouteScheduleQueryRepository queries,
    IIdentityUserDirectoryApi identity)
    : IQueryHandler<GetRouteSchedulesQuery, IReadOnlyList<RouteScheduleListItemResponse>>
{
    public async Task<Result<IReadOnlyList<RouteScheduleListItemResponse>>> Handle(
        GetRouteSchedulesQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        if (search is not null)
        {
            matchedUserIds =
            [
                .. (await identity.SearchUserIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasUserMatch = matchedUserIds.Length > 0;

        List<ListRow> rows = await queries.GetRouteSchedulesAsync(request, search, hasUserMatch, matchedUserIds, cancellationToken);
        return rows
            .Select(row => new RouteScheduleListItemResponse(
                row.Id,
                new ScheduleRouteRef(row.RouteId, row.RouteName ?? string.Empty),
                row.VisitorId,
                row.Weekday,
                row.CycleWeeks,
                row.CycleOffset,
                row.IsRecurring,
                row.StartDate,
                row.EndDate,
                row.IsActive))
            .ToList();
    }


}
