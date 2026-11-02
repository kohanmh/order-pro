using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedule;

public sealed record RouteScheduleDetailResponse(
    Guid Id,
    ScheduleRouteRef Route,
    Guid VisitorId,
    int Weekday,
    int CycleWeeks,
    int CycleOffset,
    bool IsRecurring,
    DateOnly? StartDate,
    DateOnly? EndDate,
    bool IsActive,
    string RowVersion,
    ScheduleSalesLineRef? SalesLine,
    Guid? RouteSalesLineId,
    Guid? VisitorSalesLineId,
    bool LinesMatch);
