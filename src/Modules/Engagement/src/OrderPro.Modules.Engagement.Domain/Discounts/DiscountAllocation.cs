namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record DiscountAllocation(Guid ItemId, long AmountMinorUnits);
