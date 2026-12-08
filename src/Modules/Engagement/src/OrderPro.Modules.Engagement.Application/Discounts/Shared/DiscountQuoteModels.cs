namespace OrderPro.Modules.Engagement.Application.Discounts.Shared;

public sealed record QuoteDiscountLine(
    Guid ItemId,
    Guid ProductId,
    Guid? VendorId,
    int Quantity,
    long UnitPriceMinorUnits,
    int PiecesPerCarton,
    IReadOnlyList<Guid> CategoryIds,
    Guid? VendorBranchId = null);

public sealed record QuoteDiscountsInput(
    Guid? CustomerId,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    Guid? PaymentMethodId,
    IReadOnlyList<string> CouponCodes,
    IReadOnlyList<QuoteDiscountLine> Lines);

public sealed record DiscountLineAllocationResponse(Guid ItemId, long AmountMinorUnits);

public sealed record AppliedDiscountResponse(
    Guid DiscountId,
    string Name,
    string Code,
    long AmountMinorUnits,
    int ReservedQuantity,
    IReadOnlyList<DiscountLineAllocationResponse> Allocations,
    decimal? AppliedTierPercent = null,
    long? AppliedTierFixedAmountMinorUnits = null);

public sealed record DiscountQuoteResponse(
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TotalMinorUnits,
    IReadOnlyList<AppliedDiscountResponse> Applied);
