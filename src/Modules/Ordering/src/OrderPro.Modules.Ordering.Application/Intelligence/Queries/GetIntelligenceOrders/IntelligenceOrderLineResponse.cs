

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;

public sealed record IntelligenceOrderLineResponse(
    Guid Id,
    Guid ProductId,
    Guid VendorProductId,
    Guid? VendorBranchId,
    int Quantity,
    long UnitPriceMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    string Currency);
