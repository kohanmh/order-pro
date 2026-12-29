namespace OrderPro.Modules.Engagement.PublicApi;

public sealed record EngagementPricePreviewItem(
    Guid ProductId,
    decimal UnitPrice,
    int Quantity,
    int PiecesPerCarton,
    IReadOnlyList<Guid> CategoryIds,
    Guid? VendorId = null);

public sealed record EngagementPricePreviewBatch(
    bool Succeeded,
    IReadOnlyList<EngagementPricePreviewResult> Items);

public sealed record EngagementPricePreviewResult(
    Guid ProductId,
    bool HasDiscount,
    decimal FinalUnitPrice,
    decimal DiscountPercent,
    decimal MaxMarginPercent = 0,
    bool HasTimedDiscount = false,
    long LineDiscountAmountMinorUnits = 0);
