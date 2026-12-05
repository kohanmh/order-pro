using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;

public sealed record MobilePromotionStatusLineRequest(
    Guid ItemId,
    Guid ProductId,
    Guid? VendorId,
    int Quantity,
    long UnitPriceMinorUnits,
    int PiecesPerCarton,
    IReadOnlyList<Guid> CategoryIds,
    Guid? VendorBranchId = null);

public sealed record MobilePromotionProgressItemResponse(
    Guid? ProductId,
    string ProductName,
    LadderProgressResponse? Progress,
    string? OrderableRemainingNote);

public sealed record MobilePromotionStatusResponse(
    Guid PromotionId,
    Guid? CartId,
    string? CartRowVersion,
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
    IReadOnlyList<Guid> CategoryIds);
