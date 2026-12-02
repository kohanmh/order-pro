using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class AddProductsOfferReuseTests
{
    [Fact]
    public async Task Load_display_products_skips_lookup_when_known_facts_cover_ids()
    {
        var lookups = new CountingLookups();
        var productId = Guid.Parse("278bb43d-c618-49c8-962d-e41407727b00");
        Dictionary<Guid, CatalogDiscountFacts> known = new()
        {
            [productId] = new CatalogDiscountFacts(
                productId,
                "tablecloth",
                "5100060",
                "piece",
                1,
                0,
                1,
                1,
                10m,
                [],
                null,
                null)
        };

        IReadOnlyDictionary<Guid, CatalogProductLookupItem> products =
            await AddProductsToCartCommandHandler.LoadDisplayProductsAsync(
                lookups,
                [productId],
                known,
                "token",
                CancellationToken.None);

        Assert.Equal(0, lookups.Calls);
        Assert.Equal("tablecloth", Assert.Single(products).Value.Name);
    }

    private sealed class CountingLookups : ICatalogProductLookupClient
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyDictionary<Guid, CatalogProductLookupItem>> GetByIdsAsync(
            IReadOnlyList<Guid> productIds,
            string accessToken,
            CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<IReadOnlyDictionary<Guid, CatalogProductLookupItem>>(
                new Dictionary<Guid, CatalogProductLookupItem>());
        }
    }
}
