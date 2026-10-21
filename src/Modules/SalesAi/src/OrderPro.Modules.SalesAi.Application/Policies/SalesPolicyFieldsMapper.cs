using OrderPro.Modules.SalesAi.Domain.Policies;

namespace OrderPro.Modules.SalesAi.Application.Policies;

internal static class SalesPolicyFieldsMapper
{
    public static SalesPolicyMutation ToMutation(SalesPolicyFields? fields, string? ruleJson = null) =>
        fields is null
            ? new SalesPolicyMutation { RuleJson = ruleJson }
            : new SalesPolicyMutation
            {
                Code = fields.Code,
                Description = fields.Description,
                RuleJson = fields.RuleJson ?? ruleJson,
                IsActive = fields.IsActive,
                Priority = fields.Priority,
                MaxDiscountPercent = fields.MaxDiscountPercent,
                MaxOffersPerDay = fields.MaxOffersPerDay,
                MinCartAmount = fields.MinCartAmount,
                RequireInStock = fields.RequireInStock,
                AllowReplenish = fields.AllowReplenish,
                AllowAbandonedCart = fields.AllowAbandonedCart,
                AllowWinback = fields.AllowWinback,
                AllowCrossSell = fields.AllowCrossSell,
                AllowUpsellPack = fields.AllowUpsellPack,
                AllowVolumeLadder = fields.AllowVolumeLadder,
                AllowBasketDeal = fields.AllowBasketDeal,
                AllowCreditOffer = fields.AllowCreditOffer,
                MaxCreditTermsDays = fields.MaxCreditTermsDays,
                WinbackIdleDays = fields.WinbackIdleDays,
                ReplenishCycleFactor = fields.ReplenishCycleFactor,
                RfmLabelsIncludeJson = fields.RfmLabelsIncludeJson,
                RfmLabelsExcludeJson = fields.RfmLabelsExcludeJson
            };
}
