using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain.Policies;

public sealed class SalesPolicy
{
    private SalesPolicy()
    {
    }

    public Guid Id { get; private set; }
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

    public static Result<SalesPolicy> Create(string name, string? ruleJson, DateTime now)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure<SalesPolicy>(SalesAiErrors.Invalid);
        }

        return new SalesPolicy
        {
            Id = Guid.NewGuid(),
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
    }
}
