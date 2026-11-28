

namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminOrderItemResponse(
    Guid Id,
    Guid OrderId,
    Guid ProductId,
    Guid VendorProductId,
    Guid? VendorBranchId,
    int Quantity,
    long UnitPriceMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    string Currency,
    string ProductNameSnapshot,
    string ProductSkuSnapshot);
