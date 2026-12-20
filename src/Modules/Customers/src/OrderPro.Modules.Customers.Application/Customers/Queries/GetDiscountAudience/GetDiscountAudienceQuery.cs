using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;

public sealed record GetDiscountAudienceQuery(Guid UserId, Guid CustomerId, Guid? StoreId, bool Delegated = false)
    : IQuery<DiscountAudienceResponse>
{
    internal bool PreserveAccessError { get; init; }
}

public sealed record DiscountAudienceResponse(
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
