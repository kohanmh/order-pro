

namespace OrderPro.Modules.Ordering.Application.VendorOrders;

public sealed record VendorOrderResponse(
    Guid Id,
    Guid OrderId,
    Guid VendorBranchId,
    string Status,
    Guid PaymentMethodId,
    Guid DeliveryMethodId,
    long SubtotalMinorUnits,
    string Notes,
    string RowVersion,
    bool Replayed);
