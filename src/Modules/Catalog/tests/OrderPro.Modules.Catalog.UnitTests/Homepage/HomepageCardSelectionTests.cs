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

        Assert.True(HomepageCardSelection.AllSectionsFilled(limits, candidates, cards));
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

        Assert.False(HomepageCardSelection.AllSectionsFilled(limits, sectionCandidates, cards));
        cards[last] = new ProductCardResponse { Id = last };
        Assert.True(HomepageCardSelection.AllSectionsFilled(limits, sectionCandidates, cards));
        Assert.Equal([next, last], HomepageCardSelection.Select(candidates, 2, cards, true)
            .Select(card => card.Id));
    }
}
