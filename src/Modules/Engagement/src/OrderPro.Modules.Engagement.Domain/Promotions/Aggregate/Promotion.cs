
using OrderPro.Modules.Engagement.Domain.Discounts;
namespace OrderPro.Modules.Engagement.Domain.Promotions;

public sealed class Promotion : Entity<Guid>
{
    private Promotion()
    {
    }
    private Promotion(
            Guid id,
            string code,
            PromotionValueKind kind,
            decimal value,
            decimal minimumAmount,
            int usageLimit,
            decimal budget,
            DateTime starts,
            DateTime ends) : base(id)
    {
        Code = code.Trim().ToUpperInvariant();
        ValueKind = kind;
        Value = value;
        MinimumAmount = minimumAmount;
        UsageLimit = usageLimit;
        Budget = budget;
        StartsAtUtc = starts;
        EndsAtUtc = ends;
        IsActive = true;
    }
    public string Code { get; private set; } = null!;
    public PromotionValueKind ValueKind { get; private set; }
    public decimal Value { get; private set; }
    public decimal MinimumAmount { get; private set; }
    public int UsageLimit { get; private set; }
    public int ReservedUses { get; private set; }
    public int CommittedUses { get; private set; }
    public decimal Budget { get; private set; }
    public decimal ReservedBudget { get; private set; }
    public decimal CommittedBudget { get; private set; }
    public DateTime StartsAtUtc { get; private set; }
    public DateTime EndsAtUtc { get; private set; }
    public bool IsActive { get; private set; } = true;
    public byte[] RowVersion { get; private set; } = [];

    public static Result<Promotion> Create(
        string code,
        PromotionValueKind kind,
        decimal value,
        decimal minimumAmount,
        int usageLimit,
        decimal budget,
        DateTime starts,
        DateTime ends)
    {
        if (string.IsNullOrWhiteSpace(code) || value <= 0 || minimumAmount < 0 || usageLimit < 0 || budget < 0 || ends <= starts)
        {
            return Result.Failure<Promotion>(PromotionErrors.InvalidConfiguration);
        }

        if (kind == PromotionValueKind.Percent && value > 100)
        {
            return Result.Failure<Promotion>(PromotionErrors.InvalidPercent);
        }

        return new Promotion(
            Guid.NewGuid(),
            code,
            kind,
            value,
            minimumAmount,
            usageLimit,
            budget,
            starts,
            ends);
    }

    public decimal Quote(decimal subtotal, DateTime at)
    {
        if (!IsActive || at < StartsAtUtc || at >= EndsAtUtc || subtotal < MinimumAmount)
        {
            return 0;
        }

        decimal amount = ValueKind == PromotionValueKind.Percent ? subtotal * Value / 100m : Value;
        return decimal.Round(Math.Min(subtotal, amount), 2, MidpointRounding.AwayFromZero);
    }

    public bool HasCapacity(decimal amount) =>
        (UsageLimit == 0 || ReservedUses + CommittedUses < UsageLimit)
        && (Budget == 0 || ReservedBudget + CommittedBudget + amount <= Budget);

    public Result Reserve(decimal amount)
    {
        if (amount <= 0 || !HasCapacity(amount))
        {
            return Result.Failure(PromotionErrors.CapacityUnavailable);
        }

        ReservedUses++;
        ReservedBudget += amount;
        return Result.Success();
    }

    public Result Commit(decimal amount)
    {
        if (ReservedUses < 1 || ReservedBudget < amount)
        {
            return Result.Failure(PromotionErrors.ReservationUnavailable);
        }

        ReservedUses--;
        ReservedBudget -= amount;
        CommittedUses++;
        CommittedBudget += amount;
        return Result.Success();
    }

    public Result Release(decimal amount)
    {
        if (ReservedUses < 1 || ReservedBudget < amount)
        {
            return Result.Failure(PromotionErrors.ReservationUnavailable);
        }

        ReservedUses--;
        ReservedBudget -= amount;
        return Result.Success();
    }

    public Result Configure(
        string code,
        PromotionValueKind kind,
        decimal value,
        decimal minimumAmount,
        int usageLimit,
        decimal budget,
        DateTime starts,
        DateTime ends,
        bool isActive)
    {
        if (string.IsNullOrWhiteSpace(code) || value <= 0 || minimumAmount < 0 || usageLimit < 0 || budget < 0 || ends <= starts)
        {
            return Result.Failure(PromotionErrors.InvalidConfiguration);
        }

        if (kind == PromotionValueKind.Percent && value > 100)
        {
            return Result.Failure(PromotionErrors.InvalidPercent);
        }

        if (budget > 0 && budget < ReservedBudget + CommittedBudget)
        {
            return Result.Failure(PromotionErrors.ConcurrencyConflict);
        }

        Code = code.Trim().ToUpperInvariant();
        ValueKind = kind;
        Value = value;
        MinimumAmount = minimumAmount;
        UsageLimit = usageLimit;
        Budget = budget;
        StartsAtUtc = starts;
        EndsAtUtc = ends;
        IsActive = isActive;
        return Result.Success();
    }

    public void Archive() => IsActive = false;
}
