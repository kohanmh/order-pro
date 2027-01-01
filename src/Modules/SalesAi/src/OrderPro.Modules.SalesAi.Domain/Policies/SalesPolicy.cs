using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain.Policies;

public sealed class SalesPolicy : AggregateRoot<Guid>
{
    private SalesPolicy() { }

    private SalesPolicy(Guid id) : base(id)
    {
    }

    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string RuleJson { get; private set; } = "{}";
    public bool IsActive { get; private set; }
    public int Priority { get; private set; }
    public decimal MaxDiscountPercent { get; private set; }
    public int MaxOffersPerDay { get; private set; }
    public decimal MinCartAmount { get; private set; }
    public bool RequireInStock { get; private set; }
    public bool AllowReplenish { get; private set; }
    public bool AllowAbandonedCart { get; private set; }
    public bool AllowWinback { get; private set; }
    public bool AllowCrossSell { get; private set; }
    public bool AllowUpsellPack { get; private set; }
    public bool AllowVolumeLadder { get; private set; }
    public bool AllowBasketDeal { get; private set; }
    public bool AllowCreditOffer { get; private set; }
    public int MaxCreditTermsDays { get; private set; }
    public int WinbackIdleDays { get; private set; }
    public decimal ReplenishCycleFactor { get; private set; }
    public string RfmLabelsIncludeJson { get; private set; } = "[]";
    public string RfmLabelsExcludeJson { get; private set; } = "[]";
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<SalesPolicy> Create(string name, string? ruleJson, DateTime now, SalesPolicyMutation? mutation = null)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure<SalesPolicy>(SalesAiErrors.Invalid);
        }

        var policy = new SalesPolicy(Guid.NewGuid())
        {
            Code = SalesAiText.Slug(normalized, 64),
            Name = normalized,
            Description = string.Empty,
            RuleJson = string.IsNullOrWhiteSpace(ruleJson) ? "{}" : ruleJson.Trim(),
            IsActive = true,
            Priority = 100,
            MaxDiscountPercent = 15m,
            MaxOffersPerDay = 8,
            MinCartAmount = 0m,
            RequireInStock = true,
            AllowReplenish = true,
            AllowAbandonedCart = true,
            AllowWinback = true,
            AllowCrossSell = true,
            AllowUpsellPack = true,
            AllowVolumeLadder = true,
            AllowBasketDeal = true,
            AllowCreditOffer = true,
            MaxCreditTermsDays = 30,
            WinbackIdleDays = 45,
            ReplenishCycleFactor = 1.20m,
            RfmLabelsIncludeJson = "[]",
            RfmLabelsExcludeJson = "[]",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        policy.Apply(mutation);
        return policy;
    }

    public Result Update(string name, DateTime now, SalesPolicyMutation mutation)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure(SalesAiErrors.Invalid);
        }

        Name = normalized;
        Apply(mutation);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    private void Apply(SalesPolicyMutation? mutation)
    {
        if (mutation is null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(mutation.Code))
        {
            Code = SalesAiText.Trim(mutation.Code, 64);
        }

        if (mutation.Description is not null)
        {
            Description = SalesAiText.Trim(mutation.Description, 4000);
        }

        if (mutation.RuleJson is not null)
        {
            RuleJson = string.IsNullOrWhiteSpace(mutation.RuleJson) ? "{}" : mutation.RuleJson.Trim();
        }

        if (mutation.IsActive is bool active)
        {
            IsActive = active;
        }

        if (mutation.Priority is int priority)
        {
            Priority = priority;
        }

        if (mutation.MaxDiscountPercent is decimal discount)
        {
            MaxDiscountPercent = discount;
        }

        if (mutation.MaxOffersPerDay is int offers)
        {
            MaxOffersPerDay = offers;
        }

        if (mutation.MinCartAmount is decimal minCart)
        {
            MinCartAmount = minCart;
        }

        if (mutation.RequireInStock is bool requireInStock)
        {
            RequireInStock = requireInStock;
        }

        if (mutation.AllowReplenish is bool allowReplenish)
        {
            AllowReplenish = allowReplenish;
        }

        if (mutation.AllowAbandonedCart is bool allowAbandonedCart)
        {
            AllowAbandonedCart = allowAbandonedCart;
        }

        if (mutation.AllowWinback is bool allowWinback)
        {
            AllowWinback = allowWinback;
        }

        if (mutation.AllowCrossSell is bool allowCrossSell)
        {
            AllowCrossSell = allowCrossSell;
        }

        if (mutation.AllowUpsellPack is bool allowUpsellPack)
        {
            AllowUpsellPack = allowUpsellPack;
        }

        if (mutation.AllowVolumeLadder is bool allowVolumeLadder)
        {
            AllowVolumeLadder = allowVolumeLadder;
        }

        if (mutation.AllowBasketDeal is bool allowBasketDeal)
        {
            AllowBasketDeal = allowBasketDeal;
        }

        if (mutation.AllowCreditOffer is bool allowCreditOffer)
        {
            AllowCreditOffer = allowCreditOffer;
        }

        if (mutation.MaxCreditTermsDays is int creditDays)
        {
            MaxCreditTermsDays = creditDays;
        }

        if (mutation.WinbackIdleDays is int winbackDays)
        {
            WinbackIdleDays = winbackDays;
        }

        if (mutation.ReplenishCycleFactor is decimal factor)
        {
            ReplenishCycleFactor = factor;
        }

        if (mutation.RfmLabelsIncludeJson is not null)
        {
            RfmLabelsIncludeJson = SalesAiText.Trim(mutation.RfmLabelsIncludeJson, 2000);
        }

        if (mutation.RfmLabelsExcludeJson is not null)
        {
            RfmLabelsExcludeJson = SalesAiText.Trim(mutation.RfmLabelsExcludeJson, 2000);
        }
    }
}
