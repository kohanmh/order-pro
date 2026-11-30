

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

public sealed record CartVendorBranchResponse(
    Guid VendorId,
    string VendorName,
    Guid VendorBranchId,
    string VendorBranchName,
    IReadOnlyList<CartItemResponse> Items,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long PayableMinorUnits,
    decimal Price = 0,
    decimal BasePrice = 0,
    decimal DiscountPrice = 0,
    decimal FinalPrice = 0);

public sealed record CartResponse(
    Guid Id,
    Guid CustomerId,
    Guid? StoreId,
    IReadOnlyList<string> CouponCodes,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TotalMinorUnits,
    string Currency,
    string RowVersion,
    bool Replayed,
    IReadOnlyList<CartVendorBranchResponse> VendorBranches,
    long TaxMinorUnits = 0,
    long SavingsMinorUnits = 0,
    string NextDiscountHint = "",
    decimal Price = 0,
    decimal BasePrice = 0,
    decimal DiscountPrice = 0,
    decimal FinalPrice = 0,
    bool PricingComplete = false);
