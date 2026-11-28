

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

internal sealed record CartReadRow(
    Guid Id,
    Guid CustomerId,
    Guid? StoreId,
    string CouponCodes,
    byte[] RowVersion);
