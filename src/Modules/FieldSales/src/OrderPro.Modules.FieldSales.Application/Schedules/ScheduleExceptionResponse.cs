namespace OrderPro.Modules.FieldSales.Application.Schedules;

public sealed record ScheduleExceptionResponse(
    Guid Id,
    DateTime Date,
    Guid? RouteId,
    Guid? VisitorId,
    string Action,
    Guid? ReplacementVisitorId,
    string Reason,
    DateTime CreatedAtUtc);
