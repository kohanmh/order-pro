using RouteScheduleEntity = OrderPro.Modules.FieldSales.Domain.SalesRoutes.RouteSchedule;
using ScheduleExceptionEntity = OrderPro.Modules.FieldSales.Domain.SalesRoutes.ScheduleException;

namespace OrderPro.Modules.FieldSales.Application.Schedules;

internal static class ScheduleMapper
{
    internal static RouteScheduleResponse Map(RouteScheduleEntity schedule) =>
        new(
            schedule.Id,
            schedule.RouteId,
            schedule.VisitorId,
            schedule.Weekday,
            schedule.CycleWeeks,
            schedule.CycleOffset,
            schedule.IsRecurring,
            schedule.StartDate,
            schedule.EndDate,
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
            row.IsRecurring,
            row.StartDate,
            row.EndDate,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion ?? []),
            row.RouteSalesLineId,
            row.VisitorSalesLineId,
            row.LinesMatch);

    internal static ScheduleExceptionResponse Map(ScheduleExceptionEntity exception) =>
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
        bool IsRecurring,
        DateOnly? StartDate,
        DateOnly? EndDate,
        bool IsActive,
        byte[] RowVersion,
        Guid? RouteSalesLineId,
        Guid? VisitorSalesLineId,
        bool LinesMatch);
}
