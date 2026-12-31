using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedule;

internal sealed class GetRouteScheduleQueryHandler(IRouteScheduleQueryRepository queries)
    : IQueryHandler<GetRouteScheduleQuery, RouteScheduleDetailResponse>
{
    public async Task<Result<RouteScheduleDetailResponse>> Handle(
        GetRouteScheduleQuery request,
        CancellationToken cancellationToken)
    {
        DetailRow? row = await queries.GetRouteScheduleAsync(request, cancellationToken);
        if (row is null)
        {
            return Result.Failure<RouteScheduleDetailResponse>(
                SalesRouteErrors.ScheduleNotFound(request.ScheduleId));
        }

        ScheduleSalesLineRef? salesLine = row.SalesLineId is Guid salesLineId
            ? new ScheduleSalesLineRef(salesLineId, row.SalesLineName ?? string.Empty)
            : null;

        return new RouteScheduleDetailResponse(
            row.Id,
            new ScheduleRouteRef(row.RouteId, row.RouteName ?? string.Empty),
            row.VisitorId,
            row.Weekday,
            row.CycleWeeks,
            row.CycleOffset,
            row.IsRecurring,
            row.StartDate,
            row.EndDate,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion ?? []),
            salesLine,
            row.RouteSalesLineId,
            row.VisitorSalesLineId,
            row.LinesMatch);
    }


}
