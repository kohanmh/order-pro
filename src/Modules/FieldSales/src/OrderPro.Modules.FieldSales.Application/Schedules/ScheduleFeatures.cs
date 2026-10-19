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

public sealed record ScheduleExceptionResponse(
    Guid Id,
    DateTime Date,
    Guid? RouteId,
    Guid? VisitorId,
    string Action,
    Guid? ReplacementVisitorId,
    string Reason,
    DateTime CreatedAtUtc);

internal static class ScheduleMapper
{
    internal static RouteScheduleResponse Map(RouteSchedule schedule) =>
        new(
            schedule.Id,
            schedule.RouteId,
            schedule.VisitorId,
            schedule.Weekday,
            schedule.CycleWeeks,
            schedule.CycleOffset,
            schedule.IsActive,
            Convert.ToBase64String(schedule.RowVersion ?? []));

    internal static RouteScheduleResponse Map(ScheduleRow row) =>
        new(
            row.Id,
            row.RouteId,
            row.VisitorId,
            row.Weekday,
            row.CycleWeeks,
            row.CycleOffset,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion ?? []),
            row.RouteSalesLineId,
            row.VisitorSalesLineId,
            row.LinesMatch);

    internal static ScheduleExceptionResponse Map(ScheduleException exception) =>
        new(
            exception.Id,
            exception.Date.ToDateTime(TimeOnly.MinValue),
            exception.RouteId,
            exception.VisitorId,
            exception.Action.ToString(),
            exception.ReplacementVisitorId,
            exception.Reason,
            exception.CreatedAtUtc);

    internal sealed record ScheduleRow(
        Guid Id,
        Guid RouteId,
        Guid VisitorId,
        int Weekday,
        int CycleWeeks,
        int CycleOffset,
        bool IsActive,
        byte[] RowVersion,
        Guid? RouteSalesLineId,
        Guid? VisitorSalesLineId,
        bool LinesMatch);
}













