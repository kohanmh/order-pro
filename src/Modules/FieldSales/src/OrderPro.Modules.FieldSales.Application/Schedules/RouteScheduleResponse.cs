namespace OrderPro.Modules.FieldSales.Application.Schedules;

public sealed record RouteScheduleResponse(
    Guid Id,
    Guid RouteId,
    Guid VisitorId,
    int Weekday,
    int CycleWeeks,
    int CycleOffset,
    bool IsRecurring,
    DateOnly? StartDate,
    DateOnly? EndDate,
    bool IsActive,
    string RowVersion,
    Guid? RouteSalesLineId = null,
    Guid? VisitorSalesLineId = null,
    bool LinesMatch = true);
