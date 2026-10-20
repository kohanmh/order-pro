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
                return FromPolicy(selected);
            }
        }

        IReadOnlyList<SalesPolicyRules> rules = [.. active.Select(FromPolicy)];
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
        if (provided is decimal value)
        {
            return value;
        }

        if (listPriceMinorUnits is > 0)
        {
            return Math.Round((listPriceMinorUnits.Value - offerPriceMinorUnits) / listPriceMinorUnits.Value * 100m, 4);
        }

        return 0m;
    }

    public static (decimal OfferPrice, decimal DiscountPercent) BoundOfferPrice(
        SalesPolicyRules rules,
        decimal? listPriceMinorUnits,
        decimal offerPriceMinorUnits,
        decimal discountPercent)
    {
        if (rules.MaxDiscountPercent is not decimal cap)
        {
            return (offerPriceMinorUnits, discountPercent);
        }

        decimal ceiling = Math.Max(0m, cap);
        if (discountPercent <= ceiling)
        {
            return (offerPriceMinorUnits, discountPercent);
        }

        if (listPriceMinorUnits is not > 0)
        {
            return (offerPriceMinorUnits, ceiling);
        }

        decimal list = listPriceMinorUnits.Value;
        decimal capped = Math.Round(list * (100m - ceiling) / 100m, 2);
        return (Math.Min(list, capped), ceiling);
    }

    public static Result DiscountAllowed(SalesPolicyRules rules, decimal discountPercent)
    {
        if (rules.MaxDiscountPercent is decimal cap && discountPercent > cap)
        {
            return Result.Failure(SalesAiErrors.PolicyBlocked($"Discount {discountPercent} exceeds policy cap {cap}"));
        }

        return Result.Success();
    }

    private static SalesPolicyRules FromPolicy(SalesPolicy policy)
    {
        SalesPolicyRules parsed = SalesPolicyRulesParser.Parse(policy.RuleJson);
        return parsed with
        {
            Code = string.IsNullOrWhiteSpace(parsed.Code) ? policy.Code : parsed.Code,
            Priority = parsed.Priority == 0 ? policy.Priority : parsed.Priority,
            MaxDiscountPercent = parsed.MaxDiscountPercent ?? policy.MaxDiscountPercent,
            MaxOffersPerDay = parsed.MaxOffersPerDay ?? policy.MaxOffersPerDay
        };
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
