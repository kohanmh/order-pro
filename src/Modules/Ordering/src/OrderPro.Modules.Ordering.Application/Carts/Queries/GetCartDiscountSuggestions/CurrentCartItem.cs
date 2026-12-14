namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed record CurrentCartItem(
    Guid Id, Guid ProductId, Guid VendorProductId, Guid? VendorBranchId, int Quantity);
