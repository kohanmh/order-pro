
using OrderPro.Modules.Engagement.Domain.Discounts;
namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

internal sealed class DiscountDataRow
{
    public string? ComboRulesJson { get; init; }
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
    public bool RequiresCode { get; init; }
    public DiscountCategory Category { get; init; }
    public string ValueKind { get; init; } = string.Empty;
    public decimal Value { get; init; }
    public decimal MinimumCartAmount { get; init; }
    public decimal MaximumDiscountAmount { get; init; }
    public Guid? PaymentMethodId { get; init; }
    public string QuantityUnit { get; init; } = string.Empty;
    public int MinimumQuantity { get; init; }
    public bool IsExclusive { get; init; }
    public bool IsActive { get; init; }
    public DateTime? StartsAtUtc { get; init; }
    public DateTime? EndsAtUtc { get; init; }
    public int Priority { get; init; }
    public int UsageLimit { get; init; }
    public int UsageCount { get; init; }
    public int ReservedUsageCount { get; init; }
    public int MaximumDiscountedQuantity { get; init; }
    public int DiscountedQuantity { get; init; }
    public int ReservedDiscountedQuantity { get; init; }
    public string? ImagePath { get; init; }

    public PromotionValueKind ReadValueKind() =>
        Enum.TryParse((ValueKind ?? string.Empty).Trim(), true, out PromotionValueKind kind)
        && Enum.IsDefined(kind) ? kind : PromotionValueKind.Fixed;

    public DiscountQuantityUnit ReadQuantityUnit() => DiscountQuantityUnits.Parse(QuantityUnit);
}
