namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartCount;

public sealed record CartCountResponse(
    int LineCount,
    int TotalQuantity);
