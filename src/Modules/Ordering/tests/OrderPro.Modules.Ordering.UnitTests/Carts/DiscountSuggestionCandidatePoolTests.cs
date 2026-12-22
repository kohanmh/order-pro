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
}
