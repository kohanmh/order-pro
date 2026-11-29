using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetHomepage;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.UnitTests.Homepage;

public sealed class HomepageCardSelectionTests
{
    [Fact]
    public void Shared_products_keep_section_order_and_membership()
    {
        var first = Guid.NewGuid();
        var shared = Guid.NewGuid();
        var second = Guid.NewGuid();
        var sectionOne = Guid.NewGuid();
        var sectionTwo = Guid.NewGuid();
        var candidates = new Dictionary<Guid, Guid[]>
        {
            [sectionOne] = [first, shared],
            [sectionTwo] = [shared, second]
        };
        var limits = new Dictionary<Guid, int> { [sectionOne] = 2, [sectionTwo] = 2 };
        var cards = new Dictionary<Guid, ProductCardResponse>
        {
            [first] = new() { Id = first },
            [shared] = new() { Id = shared },
            [second] = new() { Id = second }
        };

        Assert.True(HomepageCardSelection.AllSectionsFilled(limits, candidates, cards, cards.Keys.ToHashSet()));
        Assert.Equal([first, shared], HomepageCardSelection.Select(candidates[sectionOne], 2, cards, true)
            .Select(card => card.Id));
        Assert.Equal([shared, second], HomepageCardSelection.Select(candidates[sectionTwo], 2, cards, true)
            .Select(card => card.Id));
    }

    [Fact]
    public void Missing_first_candidate_is_replaced_by_next_eligible_product()
    {
        var missing = Guid.NewGuid();
        var next = Guid.NewGuid();
        var last = Guid.NewGuid();
        var section = Guid.NewGuid();
        Guid[] candidates = [missing, next, last];
        var limits = new Dictionary<Guid, int> { [section] = 2 };
        var sectionCandidates = new Dictionary<Guid, Guid[]> { [section] = candidates };
        var cards = new Dictionary<Guid, ProductCardResponse> { [next] = new() { Id = next } };

        Assert.False(HomepageCardSelection.AllSectionsFilled(limits, sectionCandidates, cards, new HashSet<Guid> { next }));
        cards[last] = new ProductCardResponse { Id = last };
        Assert.False(HomepageCardSelection.AllSectionsFilled(limits, sectionCandidates, cards, new HashSet<Guid> { next, last }));
        Assert.True(HomepageCardSelection.AllSectionsFilled(limits, sectionCandidates, cards, new HashSet<Guid> { missing, next, last }));
        Assert.Equal([next, last], HomepageCardSelection.Select(candidates, 2, cards, true)
            .Select(card => card.Id));
    }

    [Fact]
    public void Later_batch_priority_card_replaces_shared_earlier_batch_card()
    {
        var higherPriority = Guid.NewGuid();
        var shared = Guid.NewGuid();
        var firstSection = Guid.NewGuid();
        var secondSection = Guid.NewGuid();
        Guid[] firstBatch = [shared, .. Enumerable.Range(0, 99).Select(_ => Guid.NewGuid())];
        var candidates = new Dictionary<Guid, Guid[]>
        {
            [firstSection] = firstBatch,
            [secondSection] = [higherPriority, shared]
        };
        var limits = new Dictionary<Guid, int> { [firstSection] = 1, [secondSection] = 1 };
        var cards = new Dictionary<Guid, ProductCardResponse> { [shared] = new() { Id = shared } };
        HashSet<Guid> processed = [.. firstBatch];

        Assert.False(HomepageCardSelection.AllSectionsFilled(limits, candidates, cards, processed));
        cards[higherPriority] = new ProductCardResponse { Id = higherPriority };
        processed.Add(higherPriority);
        Assert.True(HomepageCardSelection.AllSectionsFilled(limits, candidates, cards, processed));
        Assert.Equal(higherPriority, Assert.Single(HomepageCardSelection.Select(
            candidates[secondSection], 1, cards, true)).Id);
    }

    [Fact]
    public void Rejected_later_batch_priority_card_allows_shared_card()
    {
        var higherPriority = Guid.NewGuid();
        var shared = Guid.NewGuid();
        var firstSection = Guid.NewGuid();
        var secondSection = Guid.NewGuid();
        Guid[] firstBatch = [shared, .. Enumerable.Range(0, 99).Select(_ => Guid.NewGuid())];
        var candidates = new Dictionary<Guid, Guid[]>
        {
            [firstSection] = firstBatch,
            [secondSection] = [higherPriority, shared]
        };
        var limits = new Dictionary<Guid, int> { [firstSection] = 1, [secondSection] = 1 };
        var cards = new Dictionary<Guid, ProductCardResponse> { [shared] = new() { Id = shared } };
        HashSet<Guid> processed = [.. firstBatch];

        Assert.False(HomepageCardSelection.AllSectionsFilled(limits, candidates, cards, processed));
        processed.Add(higherPriority);
        Assert.True(HomepageCardSelection.AllSectionsFilled(limits, candidates, cards, processed));
        Assert.Equal(shared, Assert.Single(HomepageCardSelection.Select(
            candidates[secondSection], 1, cards, true)).Id);
    }
}
