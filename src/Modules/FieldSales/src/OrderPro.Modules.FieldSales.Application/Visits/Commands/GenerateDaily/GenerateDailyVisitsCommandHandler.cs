using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.Abstractions.Planning;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.Planning;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.GenerateDaily;

internal sealed class GenerateDailyVisitsCommandHandler(
    IRoutePlanningReadPort planning,
    IRouteVisitCommandRepository visits,
    IDateTimeProvider clock,
    IFieldSalesTransactionExecutor transaction) : ICommandHandler<GenerateDailyVisitsCommand, GenerateDailyVisitsResponse>
{
    public Task<Result<GenerateDailyVisitsResponse>> Handle(
        GenerateDailyVisitsCommand request,
        CancellationToken cancellationToken) =>
        transaction.ExecuteSerializableAsync(async ct =>
        {
            DateOnly start = request.Day ?? DateOnly.FromDateTime(clock.UtcNow);
            int daysAhead = Math.Clamp(request.DaysAhead ?? 1, 1, 14);
            IReadOnlyList<PlanningRoute> routes = await planning.ListRoutesAsync(ct);
            IReadOnlyList<PlanningVisitor> visitors = await planning.ListVisitorsAsync(ct);
            IReadOnlyList<PlanningSchedule> schedules = await planning.ListSchedulesAsync(ct);
            IReadOnlyList<PlanningStop> stops = await planning.ListStopsAsync(ct);

            var dayResults = new List<GenerateDailyVisitsDayResult>();
            int plannedTotal = 0;
            int createdTotal = 0;
            int existingTotal = 0;
            DateTime now = clock.UtcNow;

            for (int offset = 0; offset < daysAhead; offset++)
            {
                DateOnly day = start.AddDays(offset);
                IReadOnlyList<PlanningExceptionRule> exceptions =
                    await planning.ListExceptionsAsync(day, ct);
                IReadOnlyList<PlannedVisit> planned = RoutePlanningPolicy.Plan(
                    day,
                    schedules,
                    routes,
                    visitors,
                    stops,
                    exceptions);
                IReadOnlyList<ExistingVisitKey> existingKeys =
                    await planning.ListExistingVisitKeysAsync(day, ct);
                var existingSet = existingKeys
                    .Select(x => (x.VisitorId, x.StoreId))
                    .ToHashSet();

                int created = 0;
                int existing = 0;
                foreach (PlannedVisit row in planned)
                {
                    (Guid VisitorId, Guid StoreId) key = (row.VisitorId, row.StoreId);
                    if (existingSet.Contains(key))
                    {
                        existing++;
                        continue;
                    }

                    // Stable idempotency key — same visitor/store/day always wins.
                    string clientKey =
                        $"plan:{row.VisitorId:D}:{row.StoreId:D}:{day:yyyy-MM-dd}";
                    RouteVisit? byClient = await visits.GetByClientOperationAsync(clientKey, ct);
                    if (byClient is not null)
                    {
                        existingSet.Add(key);
                        existing++;
                        continue;
                    }

                    // Admin-planned visits for the same stop also count as existing.
                    string adminKey =
                        $"admin:{row.VisitorId:D}:{row.StoreId:D}:{day:yyyy-MM-dd}";
                    RouteVisit? byAdmin = await visits.GetByClientOperationAsync(adminKey, ct);
                    if (byAdmin is not null)
                    {
                        existingSet.Add(key);
                        existing++;
                        continue;
                    }

                    var visitDate = DateTime.SpecifyKind(
                        day.ToDateTime(TimeOnly.MinValue),
                        DateTimeKind.Unspecified);
                    Result<RouteVisit> insert = RouteVisit.Plan(
                        row.RouteId,
                        row.VisitorId,
                        row.StoreId,
                        row.CustomerId,
                        visitDate,
                        row.Sequence,
                        clientKey,
                        now);
                    if (insert.IsFailure)
                    {
                        return Result.Failure<GenerateDailyVisitsResponse>(insert.Error);
                    }

                    visits.Add(insert.Value);
                    existingSet.Add(key);
                    created++;
                }

                dayResults.Add(new GenerateDailyVisitsDayResult(day, planned.Count, created, existing));
                plannedTotal += planned.Count;
                createdTotal += created;
                existingTotal += existing;
            }

            return new GenerateDailyVisitsResponse(dayResults, plannedTotal, createdTotal, existingTotal);
        },
        FieldSalesErrors.ConcurrencyConflict,
        FieldSalesErrors.IdempotencyConflict,
        cancellationToken);
}
