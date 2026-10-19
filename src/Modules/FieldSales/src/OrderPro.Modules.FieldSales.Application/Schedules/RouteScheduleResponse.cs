namespace OrderPro.Modules.FieldSales.Application.Schedules;

public sealed record RouteScheduleResponse(
    Guid Id,
    Guid RouteId,
    Guid VisitorId,
    int Weekday,
    int CycleWeeks,
    int CycleOffset,
    bool IsActive,
    string RowVersion,
    Guid? RouteSalesLineId = null,
    Guid? VisitorSalesLineId = null,
    bool LinesMatch = true);
