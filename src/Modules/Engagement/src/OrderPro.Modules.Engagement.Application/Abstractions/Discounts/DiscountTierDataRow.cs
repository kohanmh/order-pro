namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

internal sealed class DiscountTierDataRow
{
    public Guid Id { get; init; }
    public Guid DiscountId { get; init; }
    public decimal? MinQuantity { get; init; }
    public decimal? MaxQuantity { get; init; }
    public decimal MinAmount { get; init; }
    public decimal MaxAmount { get; init; }
    public decimal Value { get; init; }
}
