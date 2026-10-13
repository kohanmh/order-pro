using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Policies;

internal static class SalesPolicyEvaluator
{
    public static SalesPolicyRules Combine(IEnumerable<SalesPolicy> policies, Guid? policyId)
    {
        IReadOnlyList<SalesPolicy> active = [.. policies.Where(item => item.IsActive)];
        if (policyId is Guid id && id != Guid.Empty)
        {
            SalesPolicy? selected = active.FirstOrDefault(item => item.Id == id);
            if (selected is not null)
            {
                return SalesPolicyRulesParser.Parse(selected.RuleJson);
            }
        }

        IReadOnlyList<SalesPolicyRules> rules = [.. active.Select(item => SalesPolicyRulesParser.Parse(item.RuleJson))];
        if (rules.Count == 0)
        {
            return new SalesPolicyRules(string.Empty, 0, null, null);
        }

        decimal? maxDiscount = rules.Any(item => item.MaxDiscountPercent is not null)
            ? rules.Where(item => item.MaxDiscountPercent is not null).Min(item => item.MaxDiscountPercent)
            : null;

        int? maxOffers = rules.Any(item => item.MaxOffersPerDay is not null)
            ? rules.Where(item => item.MaxOffersPerDay is not null).Min(item => item.MaxOffersPerDay)
            : null;

        SalesPolicyRules preferred = rules.OrderByDescending(item => item.Priority).First();
        return new SalesPolicyRules(preferred.Code, preferred.Priority, maxDiscount, maxOffers);
    }

    public static decimal DiscountPercent(decimal? listPriceMinorUnits, decimal offerPriceMinorUnits, decimal? provided)
    {
        if (listPriceMinorUnits is > 0)
        {
            return Math.Round((listPriceMinorUnits.Value - offerPriceMinorUnits) / listPriceMinorUnits.Value * 100m, 4);
        }

        return provided ?? 0m;
    }

    public static Result DiscountAllowed(SalesPolicyRules rules, decimal discountPercent)
    {
        if (rules.MaxDiscountPercent is decimal cap && discountPercent > cap)
        {
            return Result.Failure(SalesAiErrors.PolicyBlocked($"Discount {discountPercent} exceeds policy cap {cap}"));
        }

        return Result.Success();
    }

    public static Result DailyCapAllowed(SalesPolicyRules rules, int offersToday)
    {
        if (rules.MaxOffersPerDay is int cap && offersToday >= cap)
        {
            return Result.Failure(SalesAiErrors.DailyCapExceeded);
        }

        return Result.Success();
    }
}
