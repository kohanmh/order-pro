namespace OrderPro.Modules.SalesAi.Application.Policies;

public sealed record SalesPolicyFields
{
    public string? Code { get; init; }
    public string? Description { get; init; }
    public string? RuleJson { get; init; }
    public bool? IsActive { get; init; }
    public int? Priority { get; init; }
    public decimal? MaxDiscountPercent { get; init; }
    public int? MaxOffersPerDay { get; init; }
    public decimal? MinCartAmount { get; init; }
    public bool? RequireInStock { get; init; }
    public bool? AllowReplenish { get; init; }
    public bool? AllowAbandonedCart { get; init; }
    public bool? AllowWinback { get; init; }
    public bool? AllowCrossSell { get; init; }
    public bool? AllowUpsellPack { get; init; }
    public bool? AllowVolumeLadder { get; init; }
    public bool? AllowBasketDeal { get; init; }
    public bool? AllowCreditOffer { get; init; }
    public int? MaxCreditTermsDays { get; init; }
    public int? WinbackIdleDays { get; init; }
    public decimal? ReplenishCycleFactor { get; init; }
    public string? RfmLabelsIncludeJson { get; init; }
    public string? RfmLabelsExcludeJson { get; init; }
}
