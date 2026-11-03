using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotionDiscovery;

public sealed record LadderProgressResponse(
    bool ShowProgress,
    bool IsActive,
    string Metric,
    long CountedQuantity,
    string UnitLabel,
    long? TargetQuantity,
    string TargetLabel,
    long RemainingQuantity,
    int ProgressPercent,
    string ActiveLabel);

public sealed record PromotionDiscoveryResponse(
    Guid Id,
    string Name,
    string Category,
    string Description,
    DateTime? EndsAtUtc,
    bool EndingSoon,
    LadderProgressResponse? Progress,
    string DiscountType,
    decimal DiscountValue,
    decimal DiscountPercent,
    decimal DiscountAmount,
    bool IsExclusive,
    decimal MinimumPurchaseAmount,
    int MinimumQuantity,
    decimal MaximumDiscountAmount,
    int MaximumDiscountedQuantity,
    DateTime? StartsAtUtc,
    bool AutoApply,
    string AutoApplyNote,
    IReadOnlyList<Guid> ProductIds,
    IReadOnlyList<Guid> CategoryIds);

public sealed record DiscountHintResponse(
    Guid DiscountId,
    string Name,
    string Message,
    long MissingAmountMinorUnits,
    int MissingQuantity);

public sealed record GetPromotionsQuery() : IQuery<IReadOnlyList<PromotionDiscoveryResponse>>;

public sealed record GetDiscountHintsQuery(long SubtotalMinorUnits, int Quantity)
    : IQuery<IReadOnlyList<DiscountHintResponse>>;

public sealed record GetProductSchemesQuery(
    Guid ProductId,
    IReadOnlyList<Guid> CategoryIds,
    int Quantity,
    int PiecesPerCarton,
    Guid? CustomerId,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    long CartSubtotalMinorUnits,
    IReadOnlyList<Guid> CartProductIds) : IQuery<IReadOnlyList<PromotionDiscoveryResponse>>;

public sealed record GetDetailedDiscountHintsQuery(QuoteDiscountsInput Input)
    : IQuery<IReadOnlyList<DiscountHintResponse>>;

public sealed record PreviewProductPriceQuery(
    Guid ProductId,
    long UnitPriceMinorUnits,
    int Quantity,
    int PiecesPerCarton,
    IReadOnlyList<Guid> CategoryIds,
    Guid? CustomerId,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    Guid? VendorId = null) : IQuery<ProductPricePreviewResponse>;

public sealed record ProductPricePreviewResponse(
    bool HasDiscount,
    long OriginalPriceMinorUnits,
    long FinalPriceMinorUnits,
    long DiscountAmountMinorUnits,
    decimal DiscountPercent,
    int Quantity,
    bool HasTimedDiscount,
    DateTime? ExpiresAtUtc,
    IReadOnlyList<string> AppliedDiscountNames,
    int SuggestedQuantity = 0,
    long LineDiscountAmountMinorUnits = 0,
    decimal MaxMarginPercent = 0);

public sealed record PreviewProductPriceItem(
    Guid ProductId,
    long UnitPriceMinorUnits,
    int Quantity,
    int PiecesPerCarton,
    IReadOnlyList<Guid> CategoryIds,
    Guid? VendorId = null,
    Guid ItemId = default);

public sealed record PreviewProductPricesQuery(
    IReadOnlyList<PreviewProductPriceItem> Items,
    Guid? CustomerId,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    Guid? VendorId = null,
    IReadOnlyList<string>? CouponCodes = null)
    : IQuery<IReadOnlyList<ProductPricePreviewItemResponse>>;

public sealed record ProductPricePreviewItemResponse(
    Guid ProductId,
    bool HasDiscount,
    long OriginalPriceMinorUnits,
    long FinalPriceMinorUnits,
    long DiscountAmountMinorUnits,
    decimal DiscountPercent,
    int Quantity,
    bool HasTimedDiscount,
    DateTime? ExpiresAtUtc,
    IReadOnlyList<string> AppliedDiscountNames,
    int SuggestedQuantity = 0,
    Guid ItemId = default,
    long LineDiscountAmountMinorUnits = 0,
    decimal MaxMarginPercent = 0);

public sealed record GetAmazingProductCandidatesQuery(
    Guid CustomerId,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    IReadOnlyList<string>? CouponCodes = null) : IQuery<AmazingProductCandidatesResponse>;

public sealed record AmazingProductCandidatesResponse(
    IReadOnlyList<Guid> ProductIds,
    IReadOnlyList<AmazingComboCandidateResponse> ComboCandidates);

public sealed record AmazingComboCandidateResponse(
    Guid DiscountId,
    string Name,
    IReadOnlyList<AmazingComboProductResponse> Products);

public sealed record AmazingComboProductResponse(Guid ProductId, int Quantity);

public sealed record ValidateCouponQuery(string Code) : IQuery<CouponValidationResponse>;

public sealed record CouponValidationResponse(bool Valid, Guid? DiscountId, string Message);

public sealed record UpsellPitchLineInput(Guid ProductId, string ProductName, int Quantity, long UnitPriceMinorUnits);

public sealed record GetUpsellPitchesQuery(IReadOnlyList<UpsellPitchLineInput> Lines)
    : IQuery<IReadOnlyList<UpsellPitchResponse>>;

public sealed record UpsellPitchResponse(
    Guid ProductId,
    string ProductName,
    int UsualQuantity,
    int TargetQuantity,
    int AdditionalQuantity,
    string CurrentReward,
    string TargetReward,
    long EstimatedSavingMinorUnits,
    DateTime ExpiresAtUtc);
