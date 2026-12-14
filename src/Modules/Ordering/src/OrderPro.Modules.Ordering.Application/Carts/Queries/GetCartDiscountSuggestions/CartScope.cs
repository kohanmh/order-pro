namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed record CartScope(Guid CustomerId, Guid StoreId, string CouponCodes, byte[] RowVersion);
