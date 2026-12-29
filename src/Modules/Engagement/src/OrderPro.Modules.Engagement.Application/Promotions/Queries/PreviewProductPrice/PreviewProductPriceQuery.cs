using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrice;

public sealed record PreviewProductPriceQuery(
    Guid ProductId,
    long UnitPriceMinorUnits,
    int Quantity,
    int PiecesPerCarton,
    IReadOnlyList<Guid> CategoryIds,
    Guid? CustomerId,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    Guid? VendorId = null,
    Guid? StoreId = null,
    Guid UserId = default,
    bool ResolveAudienceFromServer = false) : IQuery<ProductPricePreviewResponse>;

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
