using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Settlements;

namespace OrderPro.Modules.Ordering.Application.Settlements.Queries.GetRouteSettlementPlan;

public sealed record GetRouteSettlementPlanQuery(Guid RouteId)
    : IQuery<IReadOnlyList<RouteSettlementPlanLineResponse>>;
