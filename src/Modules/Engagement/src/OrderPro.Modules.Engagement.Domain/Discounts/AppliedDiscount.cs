namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record AppliedDiscount(
    Guid DiscountId,
    string Name,
    string Code,
    long AmountMinorUnits,
    int ReservedQuantity,
    IReadOnlyList<DiscountAllocation> Allocations,
    decimal? AppliedTierPercent = null,
    long? AppliedTierFixedAmountMinorUnits = null);
