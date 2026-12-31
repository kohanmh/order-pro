namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedules;

internal sealed record ListRow(
    Guid Id,
    Guid RouteId,
    string? RouteName,
    Guid VisitorId,
    int Weekday,
    int CycleWeeks,
    int CycleOffset,
    bool IsRecurring,
    DateOnly? StartDate,
    DateOnly? EndDate,
    bool IsActive);
