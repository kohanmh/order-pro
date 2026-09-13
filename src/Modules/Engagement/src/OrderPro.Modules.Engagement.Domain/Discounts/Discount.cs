using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed class Discount : Entity
{
    private Discount() { }
    private Discount(Guid id, string name, string code, DiscountCategory category, PromotionValueKind valueKind, decimal value, decimal minCart, decimal maxAmount, int minQuantity, bool exclusive, bool requiresCode, int priority, int usageLimit, DateTime? start, DateTime? end, string targeting, DateTime now)
    {
        Id = id;
        Name = name;
        Code = code;
        Category = category;
        ValueKind = valueKind;
        Value = value;
        MinimumCartAmount = minCart;
        MaximumDiscountAmount = maxAmount;
        MinimumQuantity = minQuantity;
        IsExclusive = exclusive;
        RequiresCode = requiresCode;
        Priority = priority;
        UsageLimit = usageLimit;
        StartsAtUtc = start;
        EndsAtUtc = end;
        TargetingJson = targeting;
        CreatedAtUtc = now;
    }
    public Guid Id { get; private set; }
    public string Name { get; private set; } = ""; public string Code { get; private set; } = ""; public bool RequiresCode { get; private set; }
    public DiscountCategory Category { get; private set; }
    public PromotionValueKind ValueKind { get; private set; }
    public decimal Value { get; private set; }
    public decimal MinimumCartAmount { get; private set; }
    public decimal MaximumDiscountAmount { get; private set; }
    public Guid? PaymentMethodId { get; private set; }
    public DiscountQuantityUnit QuantityUnit { get; private set; }
    public int MinimumQuantity { get; private set; }
    public bool IsExclusive { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime? StartsAtUtc { get; private set; }
    public DateTime? EndsAtUtc { get; private set; }
    public int Priority { get; private set; }
    public int UsageLimit { get; private set; }
    public int UsageCount { get; private set; }
    public int ReservedUsageCount { get; private set; }
    public int MaximumDiscountedQuantity { get; private set; }
    public int DiscountedQuantity { get; private set; }
    public int ReservedDiscountedQuantity { get; private set; }
    public string TargetingJson { get; private set; } = "{}";
    public DateTime CreatedAtUtc { get; private set; }

    public static Discount Create(
        string name,
        string code,
        DiscountCategory category,
        PromotionValueKind valueKind,
        decimal value,
        decimal minCart,
        decimal maxAmount,
        int minQuantity,
        bool exclusive,
        bool requiresCode,
        int priority,
        int usageLimit,
        DateTime? start,
        DateTime? end,
        string targeting,
        DateTime now)
    {
        return new Discount(
            id: Guid.NewGuid(),
            name: name.Trim(),
            code: code.Trim().ToUpperInvariant(),
            category: category,
            valueKind: valueKind,
            value: value,
            minCart: minCart,
            maxAmount: maxAmount,
            minQuantity: minQuantity,
            exclusive: exclusive,
            requiresCode: requiresCode,
            priority: priority,
            usageLimit: usageLimit,
            start: start,
            end: end,
            targeting: targeting,
            now: now
        );
    }
}