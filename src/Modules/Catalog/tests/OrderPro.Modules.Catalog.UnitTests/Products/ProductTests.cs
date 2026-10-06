using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class ProductTests
{
    [Fact]
    public void Create_rejects_invalid_order_rules()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);

        Assert.True(Product.Create("Milk", "milk", "sku-1", ProductUnit.Piece, 0, 10, 1, 0, 1m, now).IsFailure);
        Assert.True(Product.Create("Milk", "milk", "sku-1", ProductUnit.Piece, 5, 4, 1, 0, 1m, now).IsFailure);
        Assert.True(Product.Create("Milk", "milk", "sku-1", ProductUnit.Piece, 1, 10, 0, 0, 1m, now).IsFailure);
        Assert.True(Product.Create("Milk", "milk", "sku-1", ProductUnit.Piece, 1, 10, 1, 0, -1m, now).IsFailure);
        Assert.True(Product.Create("Milk", "milk", "sku-1", ProductUnit.Piece, 5, 6, 4, 0, 1m, now).IsFailure);
    }

    [Fact]
    public void AcceptsOrderQuantity_requires_min_max_and_pack_multiple()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Product product = Product.Create("Milk", "MILK", " sku-1 ", ProductUnit.Pack, 2, 12, 2, 0, 10.125m, now).Value;

        Assert.Equal("SKU-1", product.Sku);
        Assert.Equal("milk", product.Slug);
        Assert.Equal(10.12m, product.BasePrice);
        Assert.True(product.AcceptsOrderQuantity(2));
        Assert.True(product.AcceptsOrderQuantity(12));
        Assert.False(product.AcceptsOrderQuantity(1));
        Assert.False(product.AcceptsOrderQuantity(14));
        Assert.False(product.AcceptsOrderQuantity(3));
        Assert.Equal(2, Product.FirstPackMultiple(1, 2));
    }

    [Fact]
    public void SetActive_requires_a_category_when_activating()
    {
        var createdAt = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        DateTime deactivatedAt = createdAt.AddMinutes(1);
        DateTime activatedAt = createdAt.AddMinutes(2);
        Product product = Product.Create("Milk", "milk", "sku-1", ProductUnit.Piece, 1, 10, 1, 0, 1m, createdAt).Value;

        Result unchanged = product.SetActive(true, deactivatedAt);
        Assert.True(unchanged.IsSuccess);
        Assert.Equal(createdAt, product.UpdatedAtUtc);

        Result deactivated = product.SetActive(false, deactivatedAt);
        Assert.True(deactivated.IsSuccess);
        Assert.False(product.IsActive);
        Assert.Equal(deactivatedAt, product.UpdatedAtUtc);

        Result missingCategory = product.SetActive(true, activatedAt);
        Assert.True(missingCategory.IsFailure);
        Assert.Equal(ProductErrors.ActiveProductRequiresCategory.Code, missingCategory.Error.Code);
        Assert.False(product.IsActive);

        product.ReplaceCategoryMemberships([Guid.NewGuid()]);
        Result activated = product.SetActive(true, activatedAt);
        Assert.True(activated.IsSuccess);
        Assert.True(product.IsActive);
        Assert.Equal(activatedAt, product.UpdatedAtUtc);
    }
}
