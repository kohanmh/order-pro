namespace OrderPro.Modules.Customers.PublicApi;

public sealed record CustomerCheckoutSnapshot(
    Guid CustomerId,
    Guid StoreId,
    IReadOnlyList<Guid>? AllowedPaymentMethodIds,
    IReadOnlyList<Guid>? AllowedDeliveryMethodIds,
    string DeliveryAddress,
    string RecipientName,
    string RecipientPhone,
    string CustomerName,
    string StoreName,
    string CustomerNationalCode,
    string CustomerEconomicCode,
    string CustomerAddress,
    string CustomerPostalCode,
    string StoreAddress);
