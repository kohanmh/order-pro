using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.VendorOrders;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Commands.CreateVendorOrder;

public sealed record CreateVendorOrderCommand(
    Guid OrderId,
    Guid VendorBranchId,
    Guid PaymentMethodId,
    Guid DeliveryMethodId,
    long SubtotalMinorUnits,
    string Notes,
    string IdempotencyKey) : ICommand<VendorOrderResponse>;
