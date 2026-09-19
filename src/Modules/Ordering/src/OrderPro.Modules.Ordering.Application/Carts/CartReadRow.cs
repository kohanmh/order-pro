namespace OrderPro.Modules.Ordering.Application.Carts;

internal sealed record CartReadRow(
    Guid Id,
    Guid CustomerId,
    Guid? StoreId,
    string CouponCodes,
    byte[] RowVersion);
