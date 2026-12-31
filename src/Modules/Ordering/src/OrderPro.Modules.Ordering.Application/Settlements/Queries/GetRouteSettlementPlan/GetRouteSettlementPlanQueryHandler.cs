using OrderPro.Modules.Ordering.Application.Settlements.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Settlements;

namespace OrderPro.Modules.Ordering.Application.Settlements.Queries.GetRouteSettlementPlan;

internal sealed class GetRouteSettlementPlanQueryHandler(ISettlementQueryRepository repository)
    : IQueryHandler<GetRouteSettlementPlanQuery, IReadOnlyList<RouteSettlementPlanLineResponse>>
{
    public async Task<Result<IReadOnlyList<RouteSettlementPlanLineResponse>>> Handle(
        GetRouteSettlementPlanQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Guid? routeId = await repository.FindRouteAsync(request.RouteId, cancellationToken);
        if (routeId is null)
        {
            return Result.Failure<IReadOnlyList<RouteSettlementPlanLineResponse>>(
                RoutingErrors.RouteNotFound(request.RouteId));
        }

        IReadOnlyList<RouteSettlementPlanLineResponse> lines =
            await RouteSettlementPlanLoader.LoadAsync(repository, request.RouteId, cancellationToken);
        return Result.Success(lines);
    }
}
