namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedule;

internal sealed record DetailRow(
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
    bool IsActive,
    byte[] RowVersion,
    Guid? RouteSalesLineId,
    Guid? VisitorSalesLineId,
    Guid? SalesLineId,
    string? SalesLineName,
    bool LinesMatch);
