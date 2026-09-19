namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminCartItemResponse(
    Guid Id,
    Guid CartId,
    Guid ProductId,
    Guid VendorProductId,
    Guid VendorId,
    Guid? VendorBranchId,
    int Quantity,
    long UnitPriceMinorUnits,
    string Currency);
