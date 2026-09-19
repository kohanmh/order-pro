using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.VendorOrders;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Commands.TransitionVendorOrder;

public sealed record TransitionVendorOrderCommand(
    Guid VendorOrderId,
    string Action,
    string RowVersion,
    string IdempotencyKey) : ICommand<VendorOrderResponse>;
