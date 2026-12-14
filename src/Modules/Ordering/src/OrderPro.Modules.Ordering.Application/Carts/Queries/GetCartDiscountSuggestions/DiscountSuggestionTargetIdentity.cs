namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed record DiscountSuggestionTargetIdentity(
    Guid VendorProductId,
    int CurrentQuantity,
    int TargetQuantity);
