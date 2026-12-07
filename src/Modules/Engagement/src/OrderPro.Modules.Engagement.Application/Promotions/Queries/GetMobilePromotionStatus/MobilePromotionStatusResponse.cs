using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;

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
    string QuantityUnit);
