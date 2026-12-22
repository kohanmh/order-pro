using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class DiscountSuggestionCandidatePoolTests
{
    [Fact]
    public void Related_scheme_products_are_kept_even_when_outside_the_ranked_page()
    {
        var cartProduct = Guid.NewGuid();
        var relatedProduct = Guid.NewGuid();
        Guid[] ranked = [.. Enumerable.Range(0, 100).Select(_ => Guid.NewGuid())];
        var candidates = new DiscountProductCandidates(
            ranked,
            [],
            [
                new DiscountCartonVolumeCandidate(
                    Guid.NewGuid(),
                    "carton",
                    [cartProduct, relatedProduct],
                    [new DiscountCartonVolumeTier(1, null, 0, 10)])
            ]);

        Guid[] pool = DiscountSuggestionCandidatePool.Build(
            candidates,
            new HashSet<Guid> { cartProduct },
            allowedProductIds: null);

        Assert.Contains(relatedProduct, pool);
        Assert.Equal(relatedProduct, pool[0]);
        Assert.DoesNotContain(cartProduct, pool);
    }

    [Fact]
    public void Independent_products_fill_from_the_ranked_page_after_related_items()
    {
        var independent = Guid.NewGuid();
        var candidates = new DiscountProductCandidates([independent], [], []);

        Guid[] pool = DiscountSuggestionCandidatePool.Build(
            candidates,
            new HashSet<Guid>(),
            allowedProductIds: null);

        Assert.Equal([independent], pool);
    }

    [Fact]
    public void Independent_products_from_later_candidate_pages_are_kept_in_the_pool()
    {
        Guid[] ranked = [.. Enumerable.Range(0, 150).Select(_ => Guid.NewGuid())];
        var candidates = new DiscountProductCandidates(ranked, [], []);

        Guid[] pool = DiscountSuggestionCandidatePool.Build(
            candidates,
            new HashSet<Guid>(),
            allowedProductIds: null);

        Assert.Equal(150, pool.Length);
        Assert.Equal(ranked, pool);
    }

    [Fact]
    public void Orderable_independent_cap_keeps_related_scheme_products_and_later_purchasable_items()
    {
        var related = Guid.NewGuid();
        Guid[] independent = [.. Enumerable.Range(0, 120).Select(_ => Guid.NewGuid())];
        Guid[] orderable = [related, .. independent];

        Guid[] kept = DiscountSuggestionCandidatePool.CapOrderableIndependent(
            orderable,
            new HashSet<Guid> { related });

        Assert.Equal(related, kept[0]);
        Assert.Equal(1 + DiscountSuggestionCandidatePool.IndependentPageCap, kept.Length);
        Assert.Contains(independent[0], kept);
        Assert.DoesNotContain(independent[^1], kept);
    }
}
