namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

internal sealed class DiscountTargetDataRow
{
    public Guid Id { get; init; }
    public Guid DiscountId { get; init; }
    public Guid TargetId { get; init; }
}
