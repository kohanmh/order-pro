using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Catalog.UnitTests.CommerceBaseline;

public sealed class CommerceBaselineAllowedBehaviorTests
{
    [Fact]
    public void Product1_catalog_first_valid_quantity_uses_max_of_min_12_and_offer_6()
    {
        int minimum = Math.Max(
            CommerceBaselineFixtures.Product1MinOrder,
            CommerceBaselineFixtures.Product1OfferMin);
        int firstValid = Product.FirstPackMultiple(minimum, CommerceBaselineFixtures.Product1Pack);

        Assert.Equal(12, minimum);
        Assert.Equal(12, firstValid);
    }

    [Fact]
    public void Product2_pack_1_and_carton_24_are_independent()
    {
        Assert.Equal(1, Product.FirstPackMultiple(1, CommerceBaselineFixtures.Product2Pack));
        Assert.NotEqual(CommerceBaselineFixtures.Product2Pack, CommerceBaselineFixtures.Product2Carton);
    }

    [Fact]
    public void Display_net_of_1000_at_10_percent_keeps_two_decimals_and_round_trips_list()
    {
        ProductDisplayPrices prices = ProductDisplayPricing.Compute(1000m, 10m, 0m);

        Assert.Equal(1000m, prices.Price);
        Assert.Equal(909.09m, prices.BasePrice);
        Assert.Equal(1000m, prices.FinalPrice);
        Assert.Equal(909.09m, TaxPolicy.NetFromGross(1000m, 10m));
    }

    [Fact]
    public async Task Storefront_stock_asks_inventory_only_for_the_listed_authorized_branch()
    {
        var inventory = new RecordingInventory { Available = 18m };
        var card = new ProductCardResponse
        {
            Id = CommerceBaselineFixtures.Product1,
            ListedVendorBranchId = CommerceBaselineFixtures.BranchA1,
            ListedVendorProductId = Guid.Parse("90000000-0000-4000-8000-000000000001"),
            MinOrderQuantity = 12,
            OfferMinimumQuantity = 6,
            PackSize = 6
        };

        ProductCardResponse stocked = Assert.Single(
            (await StorefrontStock.ApplyAsync(inventory, CommerceBaselineFixtures.Store1, [card], CancellationToken.None)).Value);

        Assert.True(stocked.InStock);
        InventoryBranchProductScope scope = Assert.Single(inventory.SeenScopes);
        Assert.Equal(CommerceBaselineFixtures.BranchA1, scope.VendorBranchId);
        Assert.Equal(12, scope.MinimumQuantities![CommerceBaselineFixtures.Product1]);
        Assert.DoesNotContain(CommerceBaselineFixtures.BranchA2Unauthorized, inventory.SeenScopes.Select(item => item.VendorBranchId));
    }

    [Fact]
    public async Task Storefront_stock_does_not_use_unauthorized_branch_when_listed_branch_is_short()
    {
        var inventory = new RecordingInventory { Available = 6m };
        var card = new ProductCardResponse
        {
            Id = CommerceBaselineFixtures.Product1,
            ListedVendorBranchId = CommerceBaselineFixtures.BranchA1,
            ListedVendorProductId = Guid.Parse("90000000-0000-4000-8000-000000000001"),
            MinOrderQuantity = 12,
            OfferMinimumQuantity = 6,
            PackSize = 6
        };

        ProductCardResponse stocked = Assert.Single(
            (await StorefrontStock.ApplyAsync(inventory, CommerceBaselineFixtures.Store1, [card], CancellationToken.None)).Value);

        Assert.False(stocked.InStock);
        Assert.Equal(CommerceBaselineFixtures.BranchA1, Assert.Single(inventory.SeenScopes).VendorBranchId);
    }

    [Fact]
    public async Task Missing_listed_offer_is_not_treated_as_in_stock()
    {
        var inventory = new RecordingInventory { Available = 240m };
        var card = new ProductCardResponse
        {
            Id = CommerceBaselineFixtures.Product1,
            MinOrderQuantity = 12,
            OfferMinimumQuantity = 6,
            PackSize = 6
        };

        ProductCardResponse stocked = Assert.Single(
            (await StorefrontStock.ApplyAsync(inventory, CommerceBaselineFixtures.Store1, [card], CancellationToken.None)).Value);

        Assert.False(stocked.InStock);
        Assert.Empty(inventory.SeenScopes);
    }

    [Fact]
    public void List_response_keeps_min_offer_pack_and_carton_as_separate_fields()
    {
        var card = new ProductCardResponse
        {
            Id = CommerceBaselineFixtures.Product1,
            MinOrderQuantity = 12,
            OfferMinimumQuantity = 6,
            PackSize = 6,
            PiecesPerCarton = 12,
            FirstValidOrderQuantity = 12
        };

        var response = GetProductsItemResponse.From(card);

        Assert.Equal(12, response.MinOrderQuantity);
        Assert.Equal(6, response.OfferMinimumQuantity);
        Assert.Equal(6, response.PackSize);
        Assert.Equal(12, response.PiecesPerCarton);
        Assert.Equal(12, response.FirstValidOrderQuantity);
    }

    private sealed class RecordingInventory : IInventoryAvailabilityApi
    {
        public decimal Available { get; set; }
        public List<InventoryBranchProductScope> SeenScopes { get; } = [];

        public Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
            Guid storeId,
            IReadOnlyList<InventoryBranchProductScope> branchProducts,
            CancellationToken cancellationToken = default)
        {
            SeenScopes.AddRange(branchProducts);
            IReadOnlyDictionary<Guid, bool> stock = branchProducts
                .SelectMany(scope => scope.ProductIds.Select(id => (
                    Id: id,
                    Meets: Available >= (scope.MinimumQuantities?.GetValueOrDefault(id) ?? 0))))
                .ToDictionary(item => item.Id, item => item.Meets);
            return Task.FromResult(stock);
        }
    }
}
