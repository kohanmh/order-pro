using OrderPro.Modules.Assistant.Application.Assistant;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class AssistantSuggestionRankerTests
{
    private static readonly Guid Bought = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Popular = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid Discounted = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    [Fact]
    public void General_intent_prefers_purchase_history_over_discount()
    {
        AssistantRankSignals signals = new(
            new Dictionary<Guid, int> { [Bought] = 10 },
            new Dictionary<Guid, int> { [Popular] = 5 },
            RelatedStoreSampleSufficient: true);

        IReadOnlyList<(AssistantRankCandidate Candidate, string Reason)> ranked = AssistantSuggestionRanker.Rank(
            [
                new AssistantRankCandidate(Discounted, "روغن", "روغن تخفیف", null, 40m, true, false),
                new AssistantRankCandidate(Bought, "روغن", "روغن خرید قبلی", null, 0m, false, false),
                new AssistantRankCandidate(Popular, "روغن", "روغن محبوب", null, 5m, true, false)
            ],
            AssistantSuggestionIntent.General,
            signals);

        Assert.Equal(Bought, ranked[0].Candidate.ProductId);
        Assert.Equal(AssistantSuggestionRanker.ReasonPreviouslyPurchased, ranked[0].Reason);
        Assert.Equal(Popular, ranked[1].Candidate.ProductId);
    }

    [Fact]
    public void Prefer_discount_intent_ranks_validated_discount_first()
    {
        AssistantRankSignals signals = new(
            new Dictionary<Guid, int> { [Bought] = 10 },
            new Dictionary<Guid, int>(),
            RelatedStoreSampleSufficient: false);

        IReadOnlyList<(AssistantRankCandidate Candidate, string Reason)> ranked = AssistantSuggestionRanker.Rank(
            [
                new AssistantRankCandidate(Bought, "روغن", "خرید قبلی", null, 5m, true, true),
                new AssistantRankCandidate(Discounted, "روغن", "پرتخفیف", null, 35m, true, true)
            ],
            AssistantSuggestionIntent.PreferDiscount,
            signals);

        Assert.Equal(Discounted, ranked[0].Candidate.ProductId);
        Assert.Equal(AssistantSuggestionRanker.ReasonValidatedDiscount, ranked[0].Reason);
    }

    [Fact]
    public void Related_store_reason_requires_sufficient_sample()
    {
        AssistantRankSignals weak = new(
            new Dictionary<Guid, int>(),
            new Dictionary<Guid, int> { [Popular] = 2 },
            RelatedStoreSampleSufficient: false);

        IReadOnlyList<(AssistantRankCandidate Candidate, string Reason)> ranked = AssistantSuggestionRanker.Rank(
            [new AssistantRankCandidate(Popular, "روغن", "روغن", null, 0m, false, false)],
            AssistantSuggestionIntent.General,
            weak);

        Assert.Equal(AssistantSuggestionRanker.ReasonRelevantAvailable, ranked[0].Reason);
    }

    [Fact]
    public void Forgotten_typical_item_not_in_cart_gets_forgotten_reason()
    {
        var forgotten = new HashSet<Guid> { Bought };
        AssistantRankSignals signals = new(
            new Dictionary<Guid, int> { [Bought] = 10 },
            new Dictionary<Guid, int>(),
            RelatedStoreSampleSufficient: false,
            ForgottenProductIds: forgotten);

        IReadOnlyList<(AssistantRankCandidate Candidate, string Reason)> ranked = AssistantSuggestionRanker.Rank(
            [new AssistantRankCandidate(Bought, "روغن", "روغن فراموش‌شده", null, 0m, false, false)],
            AssistantSuggestionIntent.General,
            signals);

        Assert.Equal(AssistantSuggestionRanker.ReasonForgotten, ranked[0].Reason);
    }

    [Fact]
    public void Strong_attribute_match_outranks_neighbourhood_popularity()
    {
        AssistantRankSignals signals = new(
            new Dictionary<Guid, int>(),
            new Dictionary<Guid, int> { [Popular] = 99 },
            RelatedStoreSampleSufficient: true);

        IReadOnlyList<(AssistantRankCandidate Candidate, string Reason)> ranked = AssistantSuggestionRanker.Rank(
            [
                new AssistantRankCandidate(Popular, "روغن", "روغن محبوب", null, 0m, false, false, AttributeMatch: 0d),
                new AssistantRankCandidate(Bought, "روغن", "روغن جامد اویلا", "اویلا", 0m, false, false, AttributeMatch: 0.9d)
            ],
            AssistantSuggestionIntent.General,
            signals);

        Assert.Equal(Bought, ranked[0].Candidate.ProductId);
        Assert.Equal(AssistantSuggestionRanker.ReasonAttributeMatch, ranked[0].Reason);
    }

    [Fact]
    public void Custom_weights_still_prefer_purchase_history_over_weak_discount()
    {
        var weights = new AssistantSuggestionRankWeights
        {
            Relevance = 0.30,
            StoreHistory = 0.40,
            Neighbourhood = 0.10,
            RealDiscount = 0.10,
            RepurchaseLikelihood = 0.05,
            GlobalPopularity = 0.05
        };
        AssistantRankSignals signals = new(
            new Dictionary<Guid, int> { [Bought] = 8 },
            new Dictionary<Guid, int>(),
            RelatedStoreSampleSufficient: false);

        IReadOnlyList<(AssistantRankCandidate Candidate, string Reason)> ranked = AssistantSuggestionRanker.Rank(
            [
                new AssistantRankCandidate(Discounted, "روغن", "تخفیف کم", null, 8m, true, false),
                new AssistantRankCandidate(Bought, "روغن", "سابقه خرید", null, 0m, false, false)
            ],
            AssistantSuggestionIntent.General,
            signals,
            weights);

        Assert.Equal(Bought, ranked[0].Candidate.ProductId);
    }
}
