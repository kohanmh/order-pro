namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscount;

public sealed record GetAdminDiscountResponse(
    Guid Id,
    string Name,
    string Code,
    string Category,
    string ValueKind,
    decimal Value,
    decimal MinimumCartAmount,
    decimal MaximumDiscountAmount,
    int MinimumQuantity,
    bool IsExclusive,
    bool RequiresCode,
    int Priority,
    int UsageLimit,
    int MaximumDiscountedQuantity,
    string QuantityUnit,
    Guid? PaymentMethodId,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    bool IsActive,
    string RowVersion,
    IReadOnlyList<GetAdminDiscountNamedRef> Categories,
    IReadOnlyList<GetAdminDiscountProductResponse> Products,
    IReadOnlyList<GetAdminDiscountVendorResponse> Vendors,
    IReadOnlyList<GetAdminDiscountNamedRef> Customers,
    IReadOnlyList<GetAdminDiscountNamedRef> CustomerCategories,
    IReadOnlyList<GetAdminDiscountNamedRef> StoreCategories,
    IReadOnlyList<GetAdminDiscountTierResponse> Tiers);

public sealed record GetAdminDiscountNamedRef(Guid Id, string Name);

public sealed record GetAdminDiscountProductResponse(Guid Id, string Name, int Quantity);

public sealed record GetAdminDiscountVendorResponse(Guid Id, string Name);

public sealed record GetAdminDiscountTierResponse(
    int MinQuantity,
    int MaxQuantity,
    decimal MinAmount,
    decimal MaxAmount,
    decimal Value,
    string? MinQuantityFraction = null,
    string? MaxQuantityFraction = null,
    long? MinQuantityNumerator = null,
    long? MinQuantityDenominator = null,
    long? MaxQuantityNumerator = null,
    long? MaxQuantityDenominator = null);
