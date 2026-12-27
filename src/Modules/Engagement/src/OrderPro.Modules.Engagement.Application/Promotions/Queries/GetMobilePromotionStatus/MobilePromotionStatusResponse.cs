using System.Text.Json.Serialization;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;

public sealed record MobilePromotionProgressItemResponse(
    Guid? ProductId,
    string ProductName,
    LadderProgressResponse? Progress,
    string? OrderableRemainingNote,
    int? RequiredQuantity);

public sealed record MobilePromotionStatusResponse(
    Guid PromotionId,
    Guid? CartId,
    string? CartRowVersion,
    bool PricingComplete,
    string StatusCode,
    bool ConditionsMeasurable,
    bool PurchaseConditionMet,
    bool Applied,
    long? AppliedAmountMinorUnits,
    string Description,
    string DiscountType,
    decimal DiscountValue,
    bool RequiresCode,
    Guid? RequiredPaymentMethodId,
    bool IsExclusive,
    decimal MinimumPurchaseAmount,
    int MinimumQuantity,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    IReadOnlyList<MobilePromotionProgressItemResponse> ProgressItems,
    IReadOnlyList<MobilePromotionProductResponse> Products,
    IReadOnlyList<Guid> CategoryIds,
    string Name,
    string Category,
    string QuantityUnit,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ComboQualification? ComboQualification = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ComboRewardKind = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<ComboGiftOption>? ComboGiftOptions = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<VolumeTierProgressResponse>? Tiers = null);
