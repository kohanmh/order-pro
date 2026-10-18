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
    IRouteVisitRepository visits,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<GenerateDailyVisitsCommand, GenerateDailyVisitsResponse>
{
    public Task<Result<GenerateDailyVisitsResponse>> Handle(
        GenerateDailyVisitsCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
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
                IReadOnlyList<PlannedVisit> missing =
                    RoutePlanningPolicy.MissingVisits(planned, existingKeys);

                int created = 0;
                int existing = planned.Count - missing.Count;
                foreach (PlannedVisit row in missing)
                {
                    string clientKey =
                        $"plan:{row.VisitorId:D}:{row.StoreId:D}:{row.VisitDate:yyyy-MM-dd}";
                    RouteVisit? byClient = await visits.GetByClientOperationAsync(clientKey, ct);
                    if (byClient is not null)
                    {
                        existing++;
                        continue;
                    }

                    Result<RouteVisit> insert = RouteVisit.Plan(
                        row.RouteId,
                        row.VisitorId,
                        row.StoreId,
                        row.CustomerId,
                        row.VisitDate.ToDateTime(TimeOnly.MinValue),
                        row.Sequence,
                        clientKey,
                        now);
                    if (insert.IsFailure)
                    {
                        return Result.Failure<GenerateDailyVisitsResponse>(insert.Error);
                    }

                    visits.Insert(insert.Value);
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
