using System.Text.Json;
using OrderPro.Modules.SalesAi.Application.Policies;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class AdminPolicyRequest
{
    public string Name { get; init; } = string.Empty;
    public string? Code { get; init; }
    public string? Description { get; init; }
    public string? IdempotencyKey { get; init; }
    public bool? IsActive { get; init; }
    public int? Priority { get; init; }
    public decimal? MaxDiscountPercent { get; init; }
    public int? MaxOffersPerDay { get; init; }
    public bool? AllowCompetitiveBasket { get; init; }
    public bool? AllowCredit { get; init; }
    public bool? AllowCustomerReturn { get; init; }
    public bool? AllowMarketingDocument { get; init; }
    public bool? AllowMarketingProposal { get; init; }
    public bool? AllowProductUpgrade { get; init; }
    public bool? AllowStockCompletion { get; init; }
    public bool? AllowTensionSelling { get; init; }
    public string? AllowedRfmTags { get; init; }
    public string? ForbiddenRfmTags { get; init; }
    public int? MaxProposedCreditTermDays { get; init; }
    public decimal? MinDocumentBasketAmount { get; init; }
    public bool? OnlyOrderableStoreProducts { get; init; }
    public decimal? StockCompletionShortagePenaltyCoefficient { get; init; }
    public int? WinbackNoOrderDaysThreshold { get; init; }

    public SalesPolicyFields ToFields()
    {
        return new SalesPolicyFields
        {
            Code = Code,
            Description = Description,
            RuleJson = JsonSerializer.Serialize(new
            {
                code = Code,
                priority = Priority,
                maxDiscountPercent = MaxDiscountPercent,
                maxOffersPerDay = MaxOffersPerDay,
                allowCompetitiveBasket = AllowCompetitiveBasket,
                allowCredit = AllowCredit,
                allowCustomerReturn = AllowCustomerReturn,
                allowMarketingDocument = AllowMarketingDocument,
                allowMarketingProposal = AllowMarketingProposal,
                allowProductUpgrade = AllowProductUpgrade,
                allowStockCompletion = AllowStockCompletion,
                allowTensionSelling = AllowTensionSelling,
                allowedRfmTags = AllowedRfmTags,
                forbiddenRfmTags = ForbiddenRfmTags,
                isActive = IsActive,
                maxProposedCreditTermDays = MaxProposedCreditTermDays,
                minDocumentBasketAmount = MinDocumentBasketAmount,
                onlyOrderableStoreProducts = OnlyOrderableStoreProducts,
                stockCompletionShortagePenaltyCoefficient = StockCompletionShortagePenaltyCoefficient,
                winbackNoOrderDaysThreshold = WinbackNoOrderDaysThreshold
            }),
            IsActive = IsActive,
            Priority = Priority,
            MaxDiscountPercent = MaxDiscountPercent,
            MaxOffersPerDay = MaxOffersPerDay,
            MinCartAmount = MinDocumentBasketAmount,
            RequireInStock = OnlyOrderableStoreProducts,
            AllowReplenish = AllowStockCompletion,
            AllowAbandonedCart = AllowMarketingProposal,
            AllowWinback = AllowCustomerReturn,
            AllowCrossSell = AllowMarketingDocument,
            AllowUpsellPack = AllowProductUpgrade,
            AllowVolumeLadder = AllowTensionSelling,
            AllowBasketDeal = AllowCompetitiveBasket,
            AllowCreditOffer = AllowCredit,
            MaxCreditTermsDays = MaxProposedCreditTermDays,
            WinbackIdleDays = WinbackNoOrderDaysThreshold,
            ReplenishCycleFactor = StockCompletionShortagePenaltyCoefficient,
            RfmLabelsIncludeJson = ToRfmJson(AllowedRfmTags),
            RfmLabelsExcludeJson = ToRfmJson(ForbiddenRfmTags)
        };
    }

    private static string ToRfmJson(string? tags)
    {
        if (string.IsNullOrWhiteSpace(tags))
        {
            return "[]";
        }

        string trimmed = tags.Trim();
        if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
        {
            return trimmed;
        }

        string[] parts =
        [
            .. trimmed.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        ];
        return JsonSerializer.Serialize(parts);
    }
}
