using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class AddProductsDisplayUnitTests
{
    [Fact]
    public async Task Immediate_and_replayed_snapshots_use_the_same_batched_catalog_display_unit()
    {
        var productId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var lookup = new RecordingLookup();
        var knownFacts = new Dictionary<Guid, CatalogDiscountFacts>
        {
            [productId] = new(productId, "Product", "SKU", "Piece", 1, 0, 1, 1,
                0m, [], null, null)
        };

        IReadOnlyDictionary<Guid, CatalogProductLookupItem> immediate =
            await AddProductsToCartCommandHandler.LoadDisplayProductsAsync(
                lookup, [productId, secondId, productId], knownFacts, "token", CancellationToken.None);
        IReadOnlyDictionary<Guid, CatalogProductLookupItem> replayed =
            await AddProductsToCartCommandHandler.LoadDisplayProductsAsync(
                lookup, [productId, secondId], new Dictionary<Guid, CatalogDiscountFacts>(),
                "token", CancellationToken.None);

        Assert.Equal("Piece", immediate[productId].Unit);
        Assert.Equal("عدد", immediate[productId].DisplayUnit);
        Assert.Equal(immediate[productId], replayed[productId]);
        Assert.Equal("Piece", immediate[secondId].Unit);
        Assert.Equal("عدد", immediate[secondId].DisplayUnit);
        var vendorId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var now = new DateTime(2026, 11, 29, 0, 0, 0, DateTimeKind.Utc);
        Cart cart = Cart.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), now).Value;
        CartItem item = CartItem.Create(cart.Id, productId, Guid.NewGuid(), vendorId,
            branchId, Guid.NewGuid(), 1, 1000, "IRR", now, now, null).Value;
        var branches = new Dictionary<Guid, VendorBranchLookupItem>
        {
            [branchId] = new(branchId, "Branch", vendorId, "Vendor", true)
        };
        CartResponse immediateCart = CartResponseFactory.Create(cart, [item], false, immediate, branches);
        CartResponse replayedCart = CartResponseFactory.Create(cart, [item], true, replayed, branches);
        CartProductRef immediateProduct = Assert.Single(Assert.Single(immediateCart.VendorBranches).Items).Product;
        CartProductRef replayedProduct = Assert.Single(Assert.Single(replayedCart.VendorBranches).Items).Product;
        Assert.Equal("Piece", immediateProduct.Unit);
        Assert.Equal("عدد", immediateProduct.DisplayUnit);
        Assert.Equal(immediateProduct, replayedProduct);
        Assert.True(replayedCart.Replayed);
        Assert.Equal(2, lookup.Calls);
        Assert.Equal([1, 2], lookup.Batches.Select(batch => batch.Count).ToArray());
    }

    private sealed class RecordingLookup : ICatalogProductLookupClient
    {
        public int Calls { get; private set; }
        public List<IReadOnlyList<Guid>> Batches { get; } = [];

        public Task<IReadOnlyDictionary<Guid, CatalogProductLookupItem>> GetByIdsAsync(
            IReadOnlyList<Guid> productIds,
            string accessToken,
            CancellationToken cancellationToken)
        {
            Calls++;
            Batches.Add(productIds);
            IReadOnlyDictionary<Guid, CatalogProductLookupItem> products = productIds
                .ToDictionary(id => id, id => new CatalogProductLookupItem(
                    id, "Product", "SKU", "Piece", "عدد"));
            return Task.FromResult(products);
        }
    }
}
