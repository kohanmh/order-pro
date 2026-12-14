using OrderPro.Modules.Assistant.Application.Ordering;

namespace OrderPro.Modules.Assistant.Application.Assistant;

internal enum AssistantSuggestionIntent
{
    General,
    PreferDiscount
}

internal sealed record AssistantRankSignals(
    IReadOnlyDictionary<Guid, int> PurchaseRecencyScore,
    IReadOnlyDictionary<Guid, int> RelatedStorePopularity,
    bool RelatedStoreSampleSufficient,
    IReadOnlySet<Guid>? ForgottenProductIds = null,
    AssistantCartStatus CartStatus = AssistantCartStatus.Unavailable,
    IReadOnlyDictionary<Guid, int>? GlobalPopularity = null);

internal sealed record AssistantRankCandidate(
    Guid ProductId,
    string GroupKey,
    string Name,
    string? Brand,
    decimal? DiscountPercent,
    bool ConditionsMet,
    bool PreferDiscountIntent,
    /// <summary>0..1 boost when brand/type/weight/packaging required by the customer matches.</summary>
    double AttributeMatch = 0d);

/// <summary>
/// Weighted ranking over purchasable candidates. Missing signals do not eliminate a product.
/// Explicit attribute matches outrank neighbourhood/global popularity.
/// </summary>
internal static class AssistantSuggestionRanker
{
    internal const string ReasonPreviouslyPurchased = "previously_purchased";
    internal const string ReasonForgotten = "forgotten_from_typical_pattern";
    internal const string ReasonRelatedStorePopular = "popular_in_related_stores";
    internal const string ReasonValidatedDiscount = "validated_discount_for_quantity";
    internal const string ReasonRelevantAvailable = "relevant_and_orderable";
    internal const string ReasonAttributeMatch = "matches_requested_attributes";

    private static readonly Dictionary<Guid, int> EmptyScores = new();

    internal static IReadOnlyList<(AssistantRankCandidate Candidate, string Reason)> Rank(
        IEnumerable<AssistantRankCandidate> candidates,
        AssistantSuggestionIntent intent,
        AssistantRankSignals signals,
        AssistantSuggestionRankWeights? weights = null)
    {
        AssistantSuggestionRankWeights w = (weights ?? AssistantSuggestionRankWeights.Default).Normalized();
        AssistantRankCandidate[] list = [.. candidates];
        if (list.Length == 0)
        {
            return [];
        }

        double maxPurchase = MaxPositive(list.Select(c =>
            signals.PurchaseRecencyScore.TryGetValue(c.ProductId, out int v) ? v : 0));
        double maxNeighbour = 0d;
        if (signals.RelatedStoreSampleSufficient)
        {
            maxNeighbour = MaxPositive(list.Select(c =>
                signals.RelatedStorePopularity.TryGetValue(c.ProductId, out int v) ? v : 0));
        }

        IReadOnlyDictionary<Guid, int> global = signals.GlobalPopularity ?? EmptyScores;
        double maxGlobal = MaxPositive(list.Select(c => global.TryGetValue(c.ProductId, out int v) ? v : 0));

        return
        [
            .. list
                .Select(candidate =>
                {
                    double score = Score(candidate, intent, signals, w, maxPurchase, maxNeighbour, maxGlobal, global);
                    return (Candidate: candidate, Reason: ReasonFor(candidate, intent, signals), Score: score);
                })
                .OrderBy(item => item.Candidate.GroupKey, StringComparer.Ordinal)
                .ThenByDescending(item => item.Score)
                .ThenBy(item => item.Candidate.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Candidate.ProductId)
                .Select(item => (item.Candidate, item.Reason))
        ];
    }

    private static string ReasonFor(
        AssistantRankCandidate candidate,
        AssistantSuggestionIntent intent,
        AssistantRankSignals signals)
    {
        if (candidate.AttributeMatch >= 0.75)
        {
            return ReasonAttributeMatch;
        }

        if (intent == AssistantSuggestionIntent.PreferDiscount
            && candidate.ConditionsMet
            && candidate.DiscountPercent is > 0)
        {
            return ReasonValidatedDiscount;
        }

        if (signals.ForgottenProductIds is { Count: > 0 }
            && signals.ForgottenProductIds.Contains(candidate.ProductId))
        {
            return ReasonForgotten;
        }

        if (signals.PurchaseRecencyScore.ContainsKey(candidate.ProductId))
        {
            return ReasonPreviouslyPurchased;
        }

        if (signals.RelatedStoreSampleSufficient
            && signals.RelatedStorePopularity.ContainsKey(candidate.ProductId))
        {
            return ReasonRelatedStorePopular;
        }

        if (candidate.ConditionsMet && candidate.DiscountPercent is > 0)
        {
            return ReasonValidatedDiscount;
        }

        return ReasonRelevantAvailable;
    }

    private static double Score(
        AssistantRankCandidate candidate,
        AssistantSuggestionIntent intent,
        AssistantRankSignals signals,
        AssistantSuggestionRankWeights w,
        double maxPurchase,
        double maxNeighbour,
        double maxGlobal,
        IReadOnlyDictionary<Guid, int> global)
    {
        double relevance = Clamp01(0.55 + 0.45 * Clamp01(candidate.AttributeMatch));

        int purchaseRaw = signals.PurchaseRecencyScore.TryGetValue(candidate.ProductId, out int purchase)
            ? purchase
            : 0;
        double history = Norm(purchaseRaw, maxPurchase);

        double neighbourhood = 0d;
        if (signals.RelatedStoreSampleSufficient
            && signals.RelatedStorePopularity.TryGetValue(candidate.ProductId, out int popular))
        {
            neighbourhood = Norm(popular, maxNeighbour);
        }

        double discount = 0d;
        if (candidate.ConditionsMet && candidate.DiscountPercent is > 0)
        {
            discount = Clamp01((double)candidate.DiscountPercent.Value / 100d);
        }

        bool forgotten = signals.ForgottenProductIds is { Count: > 0 }
            && signals.ForgottenProductIds.Contains(candidate.ProductId);
        double repurchase = forgotten ? 1d : 0.5d * history;

        int globalRaw = global.TryGetValue(candidate.ProductId, out int g) ? g : 0;
        double globalPop = Norm(globalRaw, maxGlobal);

        if (intent == AssistantSuggestionIntent.PreferDiscount)
        {
            return discount * 0.70 + relevance * 0.15 + history * 0.10 + neighbourhood * 0.05;
        }

        if (candidate.AttributeMatch >= 0.75)
        {
            return relevance * 0.55
                + history * w.StoreHistory
                + discount * w.RealDiscount
                + repurchase * w.RepurchaseLikelihood
                + neighbourhood * w.Neighbourhood * 0.25
                + globalPop * w.GlobalPopularity * 0.25;
        }

        return relevance * w.Relevance
            + history * w.StoreHistory
            + neighbourhood * w.Neighbourhood
            + discount * w.RealDiscount
            + repurchase * w.RepurchaseLikelihood
            + globalPop * w.GlobalPopularity;
    }

    private static double MaxPositive(IEnumerable<int> values)
    {
        int max = 0;
        foreach (int value in values)
        {
            if (value > max)
            {
                max = value;
            }
        }

        return max;
    }

    private static double Norm(int value, double max)
    {
        if (max <= 0 || value <= 0)
        {
            return 0d;
        }

        return Clamp01(value / max);
    }

    private static double Clamp01(double value)
    {
        if (value < 0)
        {
            return 0d;
        }

        if (value > 1)
        {
            return 1d;
        }

        return value;
    }
}
