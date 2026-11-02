using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Domain.Planning;

public sealed record PlanningRoute(Guid RouteId, bool IsActive);

public sealed record PlanningVisitor(Guid VisitorId, bool IsActive);

public sealed record PlanningSchedule(
    Guid RouteId,
    Guid VisitorId,
    bool IsActive,
    int Weekday,
    int CycleWeeks,
    int CycleOffset,
    bool IsRecurring = true,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null);

public sealed record PlanningStop(
    Guid RouteId,
    Guid StoreId,
    Guid CustomerId,
    int Sequence,
    bool MembershipIsActive,
    bool StoreIsActive);

public sealed record PlanningExceptionRule(
    DateOnly Date,
    Guid? RouteId,
    Guid? VisitorId,
    ScheduleExceptionAction Action,
    Guid? ReplacementVisitorId);

public sealed record PlannedVisit(
    Guid RouteId,
    Guid VisitorId,
    Guid StoreId,
    Guid CustomerId,
    int Sequence,
    DateOnly VisitDate);

public sealed record ExistingVisitKey(Guid VisitorId, Guid StoreId);

public static class RoutePlanningPolicy
{
    public static IReadOnlyList<PlannedVisit> Plan(
        DateOnly day,
        IEnumerable<PlanningSchedule> schedules,
        IEnumerable<PlanningRoute> routes,
        IEnumerable<PlanningVisitor> visitors,
        IEnumerable<PlanningStop> stops,
        IEnumerable<PlanningExceptionRule> exceptions)
    {
        var activeRoutes = routes.Where(x => x.IsActive).Select(x => x.RouteId).ToHashSet();
        var activeVisitors = visitors.Where(x => x.IsActive).Select(x => x.VisitorId).ToHashSet();
        ILookup<Guid, PlanningStop> activeStops = stops
            .Where(x => x.MembershipIsActive && x.StoreIsActive && x.CustomerId != Guid.Empty)
            .OrderBy(x => x.RouteId)
            .ThenBy(x => x.Sequence)
            .ThenBy(x => x.StoreId)
            .ToLookup(x => x.RouteId);
        PlanningExceptionRule[] dayExceptions = exceptions.Where(x => x.Date == day).ToArray();
        var planned = new List<PlannedVisit>();

        foreach (PlanningSchedule schedule in schedules)
        {
            if (!OccursOn(schedule, day)
                || !activeRoutes.Contains(schedule.RouteId)
                || !activeVisitors.Contains(schedule.VisitorId))
            {
                continue;
            }

            Guid visitorId = schedule.VisitorId;
            PlanningExceptionRule? exception = MostSpecific(dayExceptions, schedule);
            if (exception?.Action == ScheduleExceptionAction.Skip)
            {
                continue;
            }

            if (exception?.Action == ScheduleExceptionAction.Reassign
                && exception.ReplacementVisitorId is Guid replacement
                && activeVisitors.Contains(replacement))
            {
                visitorId = replacement;
            }

            foreach (PlanningStop stop in activeStops[schedule.RouteId])
            {
                planned.Add(new PlannedVisit(
                    schedule.RouteId,
                    visitorId,
                    stop.StoreId,
                    stop.CustomerId,
                    stop.Sequence,
                    day));
            }
        }

        return planned;
    }

    public static IReadOnlyList<PlannedVisit> MissingVisits(
        IEnumerable<PlannedVisit> planned,
        IEnumerable<ExistingVisitKey> existing)
    {
        var keys = existing.Select(x => (x.VisitorId, x.StoreId)).ToHashSet();
        var missing = new List<PlannedVisit>();
        foreach (PlannedVisit row in planned)
        {
            if (keys.Add((row.VisitorId, row.StoreId)))
            {
                missing.Add(row);
            }
        }

        return missing;
    }

    private static bool OccursOn(PlanningSchedule schedule, DateOnly day)
    {
        if (!schedule.IsActive
            || schedule.Weekday is < 0 or > 6
            || schedule.CycleWeeks is < 1 or > 8
            || schedule.CycleOffset < 0
            || schedule.CycleOffset >= schedule.CycleWeeks)
        {
            return false;
        }

        if (schedule.StartDate is not null && day < schedule.StartDate.Value)
        {
            return false;
        }

        if (schedule.EndDate is not null && day > schedule.EndDate.Value)
        {
            return false;
        }

        if (!schedule.IsRecurring)
        {
            return schedule.StartDate == day;
        }

        int saturdayFirst = ((int)day.DayOfWeek + 1) % 7;
        if (saturdayFirst != schedule.Weekday)
        {
            return false;
        }

        int week = System.Globalization.ISOWeek.GetWeekOfYear(day.ToDateTime(TimeOnly.MinValue));
        return week % schedule.CycleWeeks == schedule.CycleOffset;
    }

    private static PlanningExceptionRule? MostSpecific(
        IEnumerable<PlanningExceptionRule> values,
        PlanningSchedule schedule) =>
        values
            .Where(x => (x.RouteId is null || x.RouteId == schedule.RouteId)
                && (x.VisitorId is null || x.VisitorId == schedule.VisitorId))
            .OrderByDescending(x => (x.RouteId.HasValue ? 1 : 0) + (x.VisitorId.HasValue ? 1 : 0))
            .FirstOrDefault();
}

public readonly record struct RouteScheduleUniquenessKey(Guid RouteId, Guid VisitorId, int Weekday, int CycleOffset);

public readonly record struct RouteStoreUniquenessKey(Guid RouteId, Guid StoreId);

public readonly record struct RouteVisitUniquenessKey(Guid VisitorId, Guid StoreId, DateOnly VisitDate);

public sealed record DailyVisitCounts(int Total, int Done, int Remaining, int Ordered, int Unverified);

public static class DailyVisitSummaryPolicy
{
    public static DailyVisitCounts Summarize(IEnumerable<RouteVisit> visits)
    {
        RouteVisit[] rows = visits.ToArray();
        int done = rows.Count(x => x.Status == "done");
        return new DailyVisitCounts(
            rows.Length,
            done,
            rows.Length - done,
            rows.Count(x => x.Status == "done" && x.Outcome == "ordered"),
            rows.Count(x => x.Verification == "unverified"));
    }
}
