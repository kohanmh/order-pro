namespace OrderPro.Modules.MarketingIntel.Domain.Campaigns;

public static class CampaignSendGates
{
    public const string Control = "control";
    public const string Blacklist = "blacklist";
    public const string NoConsent = "no_consent";
    public const string ScoreThreshold = "score_threshold";
    public const string OutOfStock = "out_of_stock";
    public const string BudgetExhausted = "budget_exhausted";
    public const string FrequencyCap = "frequency_cap";
    public const string KillSwitch = "kill_switch";
    public const string NotScheduled = "not_scheduled_yet";

    public static string? EvaluateSkipReason(
        bool isControl,
        bool blacklisted,
        bool hasMarketingConsent,
        decimal? minChurnScore,
        decimal? churnScore,
        decimal? minPropensityScore,
        decimal? propensityScore,
        bool inStock,
        decimal? budgetLimit,
        decimal budgetSpent,
        decimal costPerMessage,
        int recentDeliveryCount,
        int frequencyCapCount,
        bool killSwitch)
    {
        if (isControl)
        {
            return Control;
        }

        if (blacklisted)
        {
            return Blacklist;
        }

        if (!hasMarketingConsent)
        {
            return NoConsent;
        }

        if (BelowThreshold(minChurnScore, churnScore) || BelowThreshold(minPropensityScore, propensityScore))
        {
            return ScoreThreshold;
        }

        if (!inStock)
        {
            return OutOfStock;
        }

        if (budgetLimit is decimal limit && budgetSpent + costPerMessage > limit)
        {
            return BudgetExhausted;
        }

        if (frequencyCapCount > 0 && recentDeliveryCount >= frequencyCapCount)
        {
            return FrequencyCap;
        }

        if (killSwitch)
        {
            return KillSwitch;
        }

        return null;
    }

    private static bool BelowThreshold(decimal? minimum, decimal? score) =>
        minimum is decimal min && (score is null || score < min);
}
