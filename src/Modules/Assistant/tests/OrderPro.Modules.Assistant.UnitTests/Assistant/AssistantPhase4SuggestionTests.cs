using OrderPro.Modules.Assistant.Application.Assistant;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class AssistantPhase4SuggestionTests
{
    [Fact]
    public void Solid_oil_does_not_rank_liquid_as_the_same_kind()
    {
        var source = new AssistantSubstituteSource("روغن جامد", "بهار", 12, 1000m);
        var liquid = new AssistantSubstituteCandidate(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            "روغن مایع",
            "بهار",
            12,
            900m,
            false);
        var solid = new AssistantSubstituteCandidate(
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            "روغن جامد دیگر",
            "بهار",
            12,
            950m,
            false);

        IReadOnlyList<(AssistantSubstituteCandidate Candidate, string Kind)> ranked =
            AssistantSubstituteRanker.Rank(source, [liquid, solid]);

        Assert.Equal(solid.ProductId, ranked[0].Candidate.ProductId);
        Assert.Equal(AssistantSubstituteRanker.Other, ranked[1].Kind);
    }

    [Fact]
    public void Ranking_is_stable_for_the_same_input()
    {
        var first = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var second = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        AssistantRankSignals signals = new(
            new Dictionary<Guid, int>(),
            new Dictionary<Guid, int>(),
            RelatedStoreSampleSufficient: false);
        AssistantRankCandidate[] candidates =
        [
            new AssistantRankCandidate(second, "رب", "رب ب", null, null, false, false),
            new AssistantRankCandidate(first, "رب", "رب الف", null, null, false, false)
        ];

        IReadOnlyList<(AssistantRankCandidate Candidate, string Reason)> once =
            AssistantSuggestionRanker.Rank(candidates, AssistantSuggestionIntent.General, signals);
        IReadOnlyList<(AssistantRankCandidate Candidate, string Reason)> twice =
            AssistantSuggestionRanker.Rank(candidates, AssistantSuggestionIntent.General, signals);

        Assert.Equal(once.Select(item => item.Candidate.ProductId), twice.Select(item => item.Candidate.ProductId));
        Assert.Equal(first, once[0].Candidate.ProductId);
    }

    [Fact]
    public void Insufficient_neighbour_sample_does_not_use_popularity()
    {
        var popular = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var plain = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        AssistantRankSignals signals = new(
            new Dictionary<Guid, int>(),
            new Dictionary<Guid, int> { [popular] = 9 },
            RelatedStoreSampleSufficient: false);

        IReadOnlyList<(AssistantRankCandidate Candidate, string Reason)> ranked = AssistantSuggestionRanker.Rank(
            [
                new AssistantRankCandidate(popular, "روغن", "روغن محبوب", null, null, false, false),
                new AssistantRankCandidate(plain, "روغن", "روغن ساده", null, null, false, false)
            ],
            AssistantSuggestionIntent.General,
            signals);

        Assert.DoesNotContain(ranked, item => item.Reason == AssistantSuggestionRanker.ReasonRelatedStorePopular);
        Assert.Equal(plain, ranked[0].Candidate.ProductId);
    }
}
