using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Settlements;

namespace OrderPro.Modules.Ordering.Application.Settlements.Commands.SettleDeliveryRoute;

public sealed record SettleDeliveryRouteCommand(
    Guid RouteId,
    Guid ActorId,
    string RowVersion,
    string IdempotencyKey,
    IReadOnlyList<RouteSettlementOutcome> Outcomes) : ICommand<RouteSettlementResultResponse>;
