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
                x.CycleOffset))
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
        var visitDate = day.ToDateTime(TimeOnly.MinValue);
        return await context.RouteVisits
            .AsNoTracking()
            .Where(x => x.VisitDate == visitDate)
            .Select(x => new ExistingVisitKey(x.VisitorId, x.StoreId))
            .ToListAsync(cancellationToken);
    }
}
