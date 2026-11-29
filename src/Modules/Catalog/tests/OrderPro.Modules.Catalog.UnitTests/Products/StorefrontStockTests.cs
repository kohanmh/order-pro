using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class StorefrontStockTests
{
    [Fact]
    public async Task Single_branch_uses_the_grouped_stock_result()
    {
        var productId = Guid.NewGuid();
        var inventory = new RecordingInventory();
        var card = new ProductCardResponse { Id = productId, ListedVendorBranchId = Guid.NewGuid() };

        bool inStock = await StorefrontStock.ForSelectedOfferAsync(
            inventory, Guid.NewGuid(), card, new Dictionary<Guid, bool> { [productId] = true },
            new HashSet<Guid>(), CancellationToken.None);

        Assert.True(inStock);
        Assert.Equal(0, inventory.SingleCalls);
    }

    [Fact]
    public async Task Ambiguous_product_uses_only_the_selected_offer_branch()
    {
        var productId = Guid.NewGuid();
        var chosenBranch = Guid.NewGuid();
        var inventory = new RecordingInventory { Available = 0m };
        var card = new ProductCardResponse { Id = productId, ListedVendorBranchId = chosenBranch };
        var grouped = new Dictionary<Guid, bool> { [productId] = true };
        var ambiguous = new HashSet<Guid> { productId };

        bool inStock = await StorefrontStock.ForSelectedOfferAsync(
            inventory, Guid.NewGuid(), card, grouped, ambiguous, CancellationToken.None);

        Assert.False(inStock);
        Assert.Equal(chosenBranch, inventory.SeenBranch);
        Assert.Equal(1, inventory.SingleCalls);
        Assert.False(await StorefrontStock.ForSelectedOfferAsync(
            inventory, Guid.NewGuid(), card with { ListedVendorBranchId = null },
            grouped, ambiguous, CancellationToken.None));
        Assert.Equal(1, inventory.SingleCalls);
    }

    private sealed class RecordingInventory : IInventoryApi
    {
        public decimal Available { get; init; }
        public int SingleCalls { get; private set; }
        public Guid? SeenBranch { get; private set; }

        public Task<Result<decimal>> GetAvailableQuantityAsync(
            Guid productId,
            Guid storeId,
            Guid? vendorBranchId = null,
            CancellationToken cancellationToken = default)
        {
            SingleCalls++;
            SeenBranch = vendorBranchId;
            return Task.FromResult(Result.Success(Available));
        }

        public Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
            Guid storeId,
            IReadOnlyList<InventoryBranchProductScope> branchProducts,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
