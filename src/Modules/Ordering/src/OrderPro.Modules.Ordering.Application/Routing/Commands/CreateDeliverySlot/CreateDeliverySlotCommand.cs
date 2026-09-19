using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.CreateDeliverySlot;

public sealed record CreateDeliverySlotCommand(
    Guid VendorBranchId,
    DateOnly ServiceDate,
    TimeOnly StartsAt,
    TimeOnly EndsAt,
    int CapacityOrders,
    string IdempotencyKey) : ICommand<DeliverySlotResponse>;
