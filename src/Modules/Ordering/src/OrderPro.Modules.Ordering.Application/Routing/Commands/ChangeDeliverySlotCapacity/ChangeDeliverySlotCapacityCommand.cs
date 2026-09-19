using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.ChangeDeliverySlotCapacity;

public sealed record ChangeDeliverySlotCapacityCommand(
    Guid Id,
    int CapacityOrders,
    string RowVersion,
    string IdempotencyKey) : ICommand<DeliverySlotResponse>;
