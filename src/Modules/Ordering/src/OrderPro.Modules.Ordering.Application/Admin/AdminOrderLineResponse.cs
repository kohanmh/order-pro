namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminOrderLineResponse(
    Guid Id,
    Guid ProductId,
    Guid VendorProductId,
    Guid? VendorBranchId,
    int Quantity,
    long UnitPriceMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    string Currency);
