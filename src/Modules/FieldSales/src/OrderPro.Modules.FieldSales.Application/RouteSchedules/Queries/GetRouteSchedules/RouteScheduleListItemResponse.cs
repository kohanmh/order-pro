using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedules;

/// <summary>Calendar week payload — only fields needed to place and paint schedule chips.</summary>
public sealed record RouteScheduleListItemResponse(
    Guid Id,
    ScheduleRouteRef Route,
    Guid VisitorId,
    int Weekday,
    int CycleWeeks,
    int CycleOffset,
    bool IsRecurring,
    DateOnly? StartDate,
    DateOnly? EndDate,
    bool IsActive);
