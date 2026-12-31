using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.FieldSales.Application.Abstractions.Planning;
using OrderPro.Modules.FieldSales.Domain.Planning;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales;

internal sealed class RoutePlanningReadPort(CommandRepositoryContext<FieldSalesDbContext> context) : GenericCommandRepository<RouteVisit, Guid, FieldSalesDbContext>(context), IRoutePlanningReadPort
{
    public async Task<IReadOnlyList<PlanningRoute>> ListRoutesAsync(CancellationToken cancellationToken = default) =>
        await ProjectRelatedAsync<SalesRoute, PlanningRoute>(_ => true, x => new PlanningRoute(x.Id, x.IsActive), cancellationToken);

    public async Task<IReadOnlyList<PlanningVisitor>> ListVisitorsAsync(CancellationToken cancellationToken = default) =>
        await ProjectRelatedAsync<VisitorProfile, PlanningVisitor>(_ => true, x => new PlanningVisitor(x.Id, x.IsActive), cancellationToken);

    public async Task<IReadOnlyList<PlanningSchedule>> ListSchedulesAsync(CancellationToken cancellationToken = default) =>
        await ProjectRelatedAsync<RouteSchedule, PlanningSchedule>(_ => true, x => new PlanningSchedule(
                x.RouteId,
                x.VisitorId,
                x.IsActive,
                x.Weekday,
                x.CycleWeeks,
                x.CycleOffset,
                x.IsRecurring,
                x.StartDate,
                x.EndDate), cancellationToken);

    public async Task<IReadOnlyList<PlanningStop>> ListStopsAsync(CancellationToken cancellationToken = default) =>
        await ProjectRelatedAsync<RouteStore, PlanningStop>(_ => true, x => new PlanningStop(
                x.RouteId,
                x.StoreId,
                x.CustomerId,
                x.Sequence,
                x.IsActive,
                x.StoreIsActive), cancellationToken);

    public async Task<IReadOnlyList<PlanningExceptionRule>> ListExceptionsAsync(
        DateOnly day,
        CancellationToken cancellationToken = default) =>
        await ProjectRelatedAsync<ScheduleException, PlanningExceptionRule>(x => x.Date == day, x => new PlanningExceptionRule(
                x.Date,
                x.RouteId,
                x.VisitorId,
                x.Action,
                x.ReplacementVisitorId), cancellationToken);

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

        List<ExistingVisitKey> rows = await ProjectRelatedAsync<RouteVisit, ExistingVisitKey>(x =>
                x.VisitDate >= dayStart && x.VisitDate < dayEnd
                || (x.ClientOperationId.StartsWith(planPrefix)
                        || x.ClientOperationId.StartsWith(adminPrefix))
                    && x.ClientOperationId.EndsWith(daySuffix), x => new ExistingVisitKey(x.VisitorId, x.StoreId), cancellationToken);

        return rows.Distinct().ToList();
    }
}
