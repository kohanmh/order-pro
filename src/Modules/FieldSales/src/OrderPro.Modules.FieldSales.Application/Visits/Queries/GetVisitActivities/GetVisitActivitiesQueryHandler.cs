using OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitActivities;

internal sealed class GetVisitActivitiesQueryHandler(
    IVisitQueryRepository queries,
    IOrderingVisitOrdersApi ordering)
    : IQueryHandler<GetVisitActivitiesQuery, IReadOnlyList<VisitActivityResponse>>
{
    public async Task<Result<IReadOnlyList<VisitActivityResponse>>> Handle(
        GetVisitActivitiesQuery request,
        CancellationToken cancellationToken)
    {
        Guid? actorUserId = await queries.GetVisitActivitiesOwnerAsync(request, cancellationToken);
        if (!actorUserId.HasValue)
        {
            return Result.Failure<IReadOnlyList<VisitActivityResponse>>(
                SalesRouteErrors.VisitNotFound(request.VisitId));
        }

        List<VisitActivityResponse> activities = await queries.GetVisitActivitiesRowsAsync(request, actorUserId.Value, cancellationToken);

        IReadOnlyList<OrderingVisitOrderSummary> orders = await ordering.GetVisitOrderSummariesAsync(
            request.VisitId,
            actorUserId.Value,
            cancellationToken);

        activities.AddRange(orders.Select(order => new VisitActivityResponse(
            order.Id,
            "order_submitted",
            order.CreatedAtUtc,
            JsonSerializer.Serialize(new { order.TotalMinorUnits, order.Currency }))));

        return activities
            .OrderByDescending(activity => activity.OccurredAtUtc)
            .ThenByDescending(activity => activity.Id)
            .ToList();
    }
}
