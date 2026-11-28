namespace OrderPro.Modules.Customers.PublicApi;

public sealed record CustomerStorefrontAudience(
    Guid CustomerId,
    Guid StoreId,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds);

public enum CustomerStorefrontAudienceStatus
{
    Accessible,
    CustomerNotFound,
    StoreNotAllowed,
    Unavailable
}

public sealed record CustomerStorefrontAudienceLookup(
    CustomerStorefrontAudienceStatus Status,
    CustomerStorefrontAudience? Audience);
