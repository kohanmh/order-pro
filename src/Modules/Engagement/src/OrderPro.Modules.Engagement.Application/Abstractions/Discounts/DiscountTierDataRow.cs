namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

internal sealed class DiscountTierDataRow
{
    public Guid Id { get; init; }
    public Guid DiscountId { get; init; }
    public int MinQuantity { get; init; }
    public int MaxQuantity { get; init; }
    public decimal MinAmount { get; init; }
    public decimal MaxAmount { get; init; }
    public decimal Value { get; init; }
    public long? MinQuantityNumerator { get; init; }
    public long? MinQuantityDenominator { get; init; }
    public long? MaxQuantityNumerator { get; init; }
    public long? MaxQuantityDenominator { get; init; }
}
