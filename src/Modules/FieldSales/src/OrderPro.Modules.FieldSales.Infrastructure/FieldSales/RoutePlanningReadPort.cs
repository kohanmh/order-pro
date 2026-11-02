using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.FieldSales.Application.Abstractions.Planning;
using OrderPro.Modules.FieldSales.Domain.Planning;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales;

internal sealed class RoutePlanningReadPort(FieldSalesDbContext context) : IRoutePlanningReadPort
{
    public async Task<IReadOnlyList<PlanningRoute>> ListRoutesAsync(CancellationToken cancellationToken = default) =>
        await context.SalesRoutes
            .AsNoTracking()
            .Select(x => new PlanningRoute(x.Id, x.IsActive))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PlanningVisitor>> ListVisitorsAsync(CancellationToken cancellationToken = default) =>
        await context.VisitorProfiles
            .AsNoTracking()
            .Select(x => new PlanningVisitor(x.Id, x.IsActive))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PlanningSchedule>> ListSchedulesAsync(CancellationToken cancellationToken = default) =>
        await context.RouteSchedules
            .AsNoTracking()
            .Select(x => new PlanningSchedule(
                x.RouteId,
                x.VisitorId,
                x.IsActive,
                x.Weekday,
                x.CycleWeeks,
                x.CycleOffset,
                x.IsRecurring,
                x.StartDate,
                x.EndDate))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PlanningStop>> ListStopsAsync(CancellationToken cancellationToken = default) =>
        await context.RouteStores
            .AsNoTracking()
            .Select(x => new PlanningStop(
                x.RouteId,
                x.StoreId,
                x.CustomerId,
                x.Sequence,
                x.IsActive,
                x.StoreIsActive))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PlanningExceptionRule>> ListExceptionsAsync(
        DateOnly day,
        CancellationToken cancellationToken = default) =>
        await context.ScheduleExceptions
            .AsNoTracking()
            .Where(x => x.Date == day)
            .Select(x => new PlanningExceptionRule(
                x.Date,
                x.RouteId,
                x.VisitorId,
                x.Action,
                x.ReplacementVisitorId))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ExistingVisitKey>> ListExistingVisitKeysAsync(
        DateOnly day,
        CancellationToken cancellationToken = default)
    {
        // VisitDate is datetime2 — match the calendar day (not Exact Kind/time),
        // and also plan/admin client keys for the same day so re-publish is idempotent
        // even when VisitDate was stored with a non-midnight residual.
        var dayStart = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var dayEnd = day.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        string dayToken = day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        string planPrefix = "plan:";
        string adminPrefix = "admin:";
        string daySuffix = ":" + dayToken;

        List<ExistingVisitKey> rows = await context.RouteVisits
            .AsNoTracking()
            .Where(x =>
                x.VisitDate >= dayStart && x.VisitDate < dayEnd
                || (x.ClientOperationId.StartsWith(planPrefix)
                        || x.ClientOperationId.StartsWith(adminPrefix))
                    && x.ClientOperationId.EndsWith(daySuffix))
            .Select(x => new ExistingVisitKey(x.VisitorId, x.StoreId))
            .ToListAsync(cancellationToken);

        return rows.Distinct().ToList();
    }
}
