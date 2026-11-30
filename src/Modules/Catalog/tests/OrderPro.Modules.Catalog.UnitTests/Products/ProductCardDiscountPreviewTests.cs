using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class ProductCardDiscountPreviewTests
{
    [Fact]
    public async Task FutureTierDoesNotBecomeCurrentDiscount()
    {
        var productId = Guid.NewGuid();
        ProductCardResponse card = new()
        {
            Id = productId,
            Price = 1_000m,
            FirstValidOrderQuantity = 1,
            PiecesPerCarton = 1
        };

        IReadOnlyList<ProductCardResponse> result = await ProductCardDiscounts.ApplyAsync(
            new FutureTierPreview(productId),
            [card],
            null,
            Guid.NewGuid(),
            null,
            CancellationToken.None);

        ProductCardResponse priced = Assert.Single(result);
        Assert.Equal(1_000m, priced.FinalPrice);
        Assert.Equal(0m, priced.DiscountPercent);
        Assert.Equal(0m, priced.CurrentMarginPercent);
        Assert.Equal(4m, priced.MaxMarginPercent);
    }

    private sealed class FutureTierPreview(Guid productId) : IProductPricePreview
    {
        public Task<Result<IReadOnlyList<CatalogPricePreviewResult>>> PreviewManyAsync(
            IReadOnlyList<CatalogPricePreviewItem> items,
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid? vendorId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<IReadOnlyList<CatalogPricePreviewResult>>(
                [new CatalogPricePreviewResult(productId, false, 1_000m, 0m, 4m)]));
    }
}
