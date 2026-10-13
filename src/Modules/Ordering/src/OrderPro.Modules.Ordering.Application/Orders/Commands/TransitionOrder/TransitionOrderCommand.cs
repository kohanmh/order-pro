using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.TransitionOrder;

public sealed record TransitionOrderCommand(
    Guid ActorUserId,
    Guid OrderId,
    string Action,
    string RowVersion,
    string IdempotencyKey,
    string? Reason = null) : ICommand<OrderStateResponse>;
