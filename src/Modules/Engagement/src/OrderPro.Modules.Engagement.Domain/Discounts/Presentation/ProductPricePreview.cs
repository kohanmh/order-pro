namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record ProductPricePreview(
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
