using System.Text.Json.Serialization;
using OrderPro.Modules.Engagement.Domain.Discounts;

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
    IReadOnlyList<GetAdminDiscountTierResponse> Tiers,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ComboDiscountRules? ComboRules = null,
    string? ImagePath = null);

public sealed record GetAdminDiscountNamedRef(Guid Id, string Name);

public sealed record GetAdminDiscountProductResponse(Guid Id, string Name, int Quantity);

public sealed record GetAdminDiscountVendorResponse(Guid Id, string Name);

public sealed record GetAdminDiscountTierResponse(
    Guid Id,
    decimal? MinQuantity,
    decimal? MaxQuantity,
    string RewardKind,
    decimal? Percent,
    decimal? FixedAmount,
    IReadOnlyList<GetAdminDiscountGiftOptionResponse> GiftOptions,
    int TierOrder = 0,
    string CalculationBasis = "Stepped",
    decimal? MinValue = null,
    decimal? MaxValue = null,
    IReadOnlyList<GetAdminDiscountProductResponse>? Products = null,
    int? MinDistinctProducts = null,
    int? MaxDistinctProducts = null,
    decimal? MinCartons = null,
    decimal? MaxCartons = null,
    long? MinAmount = null,
    long? MaxAmount = null,
    string RewardScope = "QualifiedProducts",
    IReadOnlyList<GetAdminDiscountTierProductResponse>? TierProducts = null);

public sealed record GetAdminDiscountTierProductResponse(
    Guid ProductId,
    int? MinQuantity,
    int? MaxQuantity,
    bool IsRequired);

public sealed record GetAdminDiscountGiftOptionResponse(
    Guid Id,
    IReadOnlyList<GetAdminDiscountGiftItemResponse> Items,
    string Title = "");

public sealed record GetAdminDiscountGiftItemResponse(Guid ProductId, string Name, int Quantity, string Unit);
