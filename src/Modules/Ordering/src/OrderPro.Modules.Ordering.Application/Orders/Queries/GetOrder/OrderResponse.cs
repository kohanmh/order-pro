

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;

public sealed record OrderResponse(
    Guid Id,
    Guid CustomerId,
    Guid? StoreId,
    string Status,
    long TotalMinorUnits,
    string Currency,
    DateTime CreatedAtUtc,
    IReadOnlyList<OrderLineResponse> Lines,
    string OrderNumber,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    string CustomerName,
    string StoreName,
    string VendorName,
    string DeliveryAddress,
    string RecipientName,
    string RecipientPhone,
    string PaymentMethodName,
    string DeliveryMethodName,
    string Notes,
    IReadOnlyList<OrderStatusLogResponse> Logs,
    OrderCreatorResponse? Creator);
