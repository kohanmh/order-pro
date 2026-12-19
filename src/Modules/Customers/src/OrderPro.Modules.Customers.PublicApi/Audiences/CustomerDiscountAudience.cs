namespace OrderPro.Modules.Customers.PublicApi;

public sealed record CustomerDiscountAudience(
    Guid CustomerId,
    Guid? StoreId,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    IReadOnlyList<Guid>? AllowedPaymentMethodIds,
    IReadOnlyList<Guid>? AllowedDeliveryMethodIds,
    string DeliveryAddressSnapshot,
    string RecipientName,
    string RecipientPhone,
    string CustomerName,
    string StoreName,
    string CustomerNationalCode,
    string CustomerEconomicCode,
    string CustomerAddress,
    string CustomerPostalCode,
    string StoreAddress);

public sealed record CustomerDiscountAudienceLookup(
    bool Succeeded,
    CustomerDiscountAudience? Audience);
