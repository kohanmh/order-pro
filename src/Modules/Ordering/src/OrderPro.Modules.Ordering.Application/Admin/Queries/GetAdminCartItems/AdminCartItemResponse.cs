namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCartItems;

public sealed record AdminCartItemResponse(
    Guid Id,
    Guid CartId,
    Guid ProductId,
    Guid VendorProductId,
    Guid VendorId,
    Guid? VendorBranchId,
    int Quantity,
    long UnitPriceMinorUnits,
    long TotalMinorUnits,
    string Currency,
    DateTime PricedAtUtc);
