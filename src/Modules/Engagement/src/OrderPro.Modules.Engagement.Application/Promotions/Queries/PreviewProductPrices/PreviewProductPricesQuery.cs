using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;

public sealed record PreviewProductPriceItem(
    Guid ProductId,
    long UnitPriceMinorUnits,
    int Quantity,
    int PiecesPerCarton,
    IReadOnlyList<Guid> CategoryIds,
    Guid? VendorId = null,
    Guid ItemId = default,
    Guid CorrelationId = default);

public sealed record PreviewProductPricesQuery(
    IReadOnlyList<PreviewProductPriceItem> Items,
    Guid? CustomerId,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    Guid? VendorId = null,
    IReadOnlyList<string>? CouponCodes = null,
    Guid? StoreId = null,
    Guid UserId = default,
    bool ResolveAudienceFromServer = false)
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
    decimal MaxMarginPercent = 0,
    Guid CorrelationId = default);
