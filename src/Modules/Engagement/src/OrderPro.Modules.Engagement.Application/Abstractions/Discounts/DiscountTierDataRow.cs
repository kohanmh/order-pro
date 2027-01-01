namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

internal sealed class DiscountTierDataRow
{
    public Guid Id { get; init; }
    public Guid DiscountId { get; init; }
    public int? MinQuantity { get; init; }
    public int? MaxQuantity { get; init; }
    public decimal? MinCartons { get; init; }
    public decimal? MaxCartons { get; init; }
    public long? MinAmount { get; init; }
    public long? MaxAmount { get; init; }
    public string RewardKind { get; init; } = "";
    public decimal? PercentValue { get; init; }
    public decimal? FixedAmount { get; init; }
    public int TierOrder { get; init; }
    public byte RewardScope { get; init; }
    public int? MinDistinctProducts { get; init; }
    public int? MaxDistinctProducts { get; init; }
}

internal sealed class DiscountTierProductDataRow
{
    public Guid Id { get; init; }
    public Guid DiscountTierId { get; init; }
    public Guid ProductId { get; init; }
    public int? MinQuantity { get; init; }
    public int? MaxQuantity { get; init; }
    public bool IsRequired { get; init; }
}

internal sealed class DiscountTierGiftOptionDataRow
{
    public Guid Id { get; init; }
    public Guid TierId { get; init; }
    public int SortOrder { get; init; }
    public string Title { get; init; } = "";
}

internal sealed class DiscountTierGiftItemDataRow
{
    public Guid Id { get; init; }
    public Guid OptionId { get; init; }
    public Guid ProductId { get; init; }
    public int Quantity { get; init; }
    public string Unit { get; init; } = "";
}
