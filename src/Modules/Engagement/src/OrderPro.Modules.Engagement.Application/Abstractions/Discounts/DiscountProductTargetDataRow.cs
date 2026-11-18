namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

internal sealed class DiscountProductTargetDataRow
{
    public Guid DiscountId { get; init; }
    public Guid ProductId { get; init; }
    public int Quantity { get; init; }
}
