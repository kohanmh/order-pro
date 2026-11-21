using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.VendorOrders;

namespace OrderPro.Modules.Ordering.Application.VendorOrders;

internal static class VendorOrderMaps
{
    public static VendorOrderResponse Map(VendorOrder order, bool replayed) =>
        new(
            order.Id,
            order.OrderId,
            order.VendorBranchId,
            OrderingStatusDisplay.VendorOrder(order.Status),
            order.PaymentMethodId,
            order.DeliveryMethodId,
            order.SubtotalMinorUnits,
            order.Notes,
            RowVersionParser.ToBase64(order.RowVersion),
            replayed);
}
