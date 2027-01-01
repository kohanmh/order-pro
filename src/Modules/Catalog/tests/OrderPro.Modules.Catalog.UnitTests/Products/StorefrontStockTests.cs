using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class StorefrontStockTests
{
    [Fact]
    public async Task Grouped_stock_must_cover_the_first_orderable_pack()
    {
        var productId = Guid.NewGuid();
        var card = new ProductCardResponse
        {
            Id = productId,
            ListedVendorBranchId = Guid.NewGuid(),
            ListedVendorProductId = Guid.NewGuid(),
            MinOrderQuantity = 4,
            OfferMinimumQuantity = 6,
            PackSize = 4
        };
        var inventory = new RecordingInventory { Available = 7m };

        Assert.False(Assert.Single((await StorefrontStock.ApplyAsync(
            inventory, Guid.NewGuid(), [card], CancellationToken.None)).Value).InStock);
        Assert.Equal(8, Assert.Single(inventory.SeenScopes).MinimumQuantities![productId]);

        inventory.Available = 8m;
        Assert.True(Assert.Single((await StorefrontStock.ApplyAsync(
            inventory, Guid.NewGuid(), [card], CancellationToken.None)).Value).InStock);
        Assert.False(Assert.Single((await StorefrontStock.ApplyAsync(
            inventory, Guid.NewGuid(), [card with { MaxOrderQuantity = 7 }], CancellationToken.None)).Value).InStock);
    }

    [Fact]
    public async Task Ambiguous_product_uses_only_the_selected_offer_branch()
    {
        var productId = Guid.NewGuid();
        var chosenBranch = Guid.NewGuid();
        var inventory = new RecordingInventory { Available = 0m };
        var card = new ProductCardResponse
        {
            Id = productId,
            ListedVendorBranchId = chosenBranch,
            ListedVendorProductId = Guid.NewGuid()
        };

        Assert.False(Assert.Single((await StorefrontStock.ApplyAsync(
            inventory, Guid.NewGuid(), [card], CancellationToken.None)).Value).InStock);
        Assert.Equal(chosenBranch, Assert.Single(inventory.SeenScopes).VendorBranchId);
        Assert.False(Assert.Single((await StorefrontStock.ApplyAsync(
            inventory, Guid.NewGuid(), [card with { ListedVendorBranchId = null }], CancellationToken.None)).Value).InStock);
    }

    private sealed class RecordingInventory : IInventoryAvailabilityApi
    {
        public decimal Available { get; set; }
        public IReadOnlyList<InventoryBranchProductScope> SeenScopes { get; private set; } = [];

        public Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
            Guid storeId,
            IReadOnlyList<InventoryBranchProductScope> branchProducts,
            CancellationToken cancellationToken = default)
        {
            SeenScopes = branchProducts;
            IReadOnlyDictionary<Guid, bool> stock = branchProducts.SelectMany(scope => scope.ProductIds
                    .Select(id => (Id: id, MeetsMinimum: Available >= scope.MinimumQuantities![id])))
                .ToDictionary(item => item.Id, item => item.MeetsMinimum);
            return Task.FromResult(stock);
        }
    }
}
