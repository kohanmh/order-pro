using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Customers;

public sealed record CustomerDiscountFacts(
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

public interface ICustomerRuleClient
{
    Task<Result<CustomerDiscountFacts>> GetAsync(
        Guid customerId,
        Guid? storeId,
        string bearer,
        CancellationToken cancellationToken);
}
