namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;

internal sealed record OrderRow(
    Guid Id,
    Guid CustomerId,
    Guid? StoreId,
    string Status,
    long TotalMinorUnits,
    string Currency,
    DateTime CreatedAtUtc,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    string CustomerNameSnapshot,
    string StoreNameSnapshot,
    string VendorNameSnapshot,
    string DeliveryAddressSnapshot,
    string RecipientNameSnapshot,
    string RecipientPhoneSnapshot,
    Guid? CreatedByUserId,
    Guid UserId);
