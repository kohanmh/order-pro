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
    AssistantCartStatus CartStatus = AssistantCartStatus.Unavailable);

internal sealed record AssistantRankCandidate(
    Guid ProductId,
    string GroupKey,
    string Name,
    string? Brand,
    decimal? DiscountPercent,
    bool ConditionsMet,
    bool PreferDiscountIntent);

/// <summary>
/// Pure ranking: relevance/group preserved; history and validated discount only reorder within related options.
/// </summary>
internal static class AssistantSuggestionRanker
{
    internal const string ReasonPreviouslyPurchased = "previously_purchased";
    internal const string ReasonForgotten = "forgotten_from_typical_pattern";
    internal const string ReasonRelatedStorePopular = "popular_in_related_stores";
    internal const string ReasonValidatedDiscount = "validated_discount_for_quantity";
    internal const string ReasonRelevantAvailable = "relevant_and_orderable";

    internal static IReadOnlyList<(AssistantRankCandidate Candidate, string Reason)> Rank(
        IEnumerable<AssistantRankCandidate> candidates,
        AssistantSuggestionIntent intent,
        AssistantRankSignals signals)
    {
        return
        [
            .. candidates
                .Select(candidate => (Candidate: candidate, Reason: ReasonFor(candidate, intent, signals), Score: Score(candidate, intent, signals)))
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

    private static long Score(
        AssistantRankCandidate candidate,
        AssistantSuggestionIntent intent,
        AssistantRankSignals signals)
    {
        long score = 0;
        decimal discount = candidate.ConditionsMet ? candidate.DiscountPercent ?? 0m : 0m;
        if (intent == AssistantSuggestionIntent.PreferDiscount)
        {
            score += (long)(discount * 1_000_000m);
            if (signals.PurchaseRecencyScore.TryGetValue(candidate.ProductId, out int purchaseBoost))
            {
                score += purchaseBoost;
            }

            return score;
        }

        if (signals.ForgottenProductIds is { Count: > 0 }
            && signals.ForgottenProductIds.Contains(candidate.ProductId))
        {
            score += 2_000_000L;
        }

        if (signals.PurchaseRecencyScore.TryGetValue(candidate.ProductId, out int purchase))
        {
            score += 1_000_000L + purchase;
        }

        if (signals.RelatedStoreSampleSufficient
            && signals.RelatedStorePopularity.TryGetValue(candidate.ProductId, out int popular))
        {
            score += 100_000L + popular;
        }

        score += (long)(discount * 10m);
        return score;
    }
}
