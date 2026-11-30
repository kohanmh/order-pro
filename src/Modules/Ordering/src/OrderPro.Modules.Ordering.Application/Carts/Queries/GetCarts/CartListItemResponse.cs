using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCarts;

// Slice-local name kept for discoverability; same type as GetCart.CartResponse.
public sealed record CartListItemResponse(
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
    bool PricingComplete = false)
{
    public static CartListItemResponse From(CartResponse cart) =>
        new(
            cart.Id,
            cart.CustomerId,
            cart.StoreId,
            cart.CouponCodes,
            cart.SubtotalMinorUnits,
            cart.DiscountMinorUnits,
            cart.TotalMinorUnits,
            cart.Currency,
            cart.RowVersion,
            cart.Replayed,
            cart.VendorBranches,
            cart.TaxMinorUnits,
            cart.SavingsMinorUnits,
            cart.NextDiscountHint,
            cart.Price,
            cart.BasePrice,
            cart.DiscountPrice,
            cart.FinalPrice,
            cart.PricingComplete);
}
