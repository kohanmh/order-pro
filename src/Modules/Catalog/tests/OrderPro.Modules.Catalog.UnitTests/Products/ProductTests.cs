using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class ProductTests
{
    private static readonly DateTime Now = new(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc);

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

    [Theory]
    [InlineData(0, 10, 1, 1, "Products.InvalidMinimumQuantity")]
    [InlineData(1, -1, 1, 1, "Products.InvalidMaximumQuantity")]
    [InlineData(1, 10, 0, 1, "Products.InvalidPackSize")]
    [InlineData(1, 10, 1, -1, "Products.InvalidBasePrice")]
    [InlineData(5, 4, 1, 1, "Products.MaximumBelowMinimum")]
    [InlineData(5, 6, 4, 1, "Products.NoPackMultipleInRange")]
    public void Create_returns_specific_order_rule_error(
        int minimum,
        int maximum,
        int packSize,
        int basePrice,
        string expectedCode)
    {
        Result<Product> result = Product.Create("Milk", "milk", "sku-1", ProductUnit.Piece, minimum, maximum, packSize, 0, basePrice, Now);

        Assert.True(result.IsFailure);
        Assert.Equal(expectedCode, result.Error.Code);
    }

    [Theory]
    [InlineData(1, 0, 1)]
    [InlineData(1, 0, 6)]
    [InlineData(3, 12, 4)]
    [InlineData(4, 4, 4)]
    public void Create_accepts_valid_order_ranges(int minimum, int maximum, int packSize)
    {
        Assert.True(Product.Create("Milk", "milk", "sku-1", ProductUnit.Piece, minimum, maximum, packSize, 0, 0m, Now).IsSuccess);
    }

    [Fact]
    public void Create_rejects_base_price_above_column_precision()
    {
        Result<Product> tooLarge = Product.Create(
            "Milk", "milk", "sku-1", ProductUnit.Piece, 1, 0, 1, 0, Product.MaxBasePrice + 0.01m, Now);
        Result<Product> atLimit = Product.Create(
            "Milk", "milk", "sku-1", ProductUnit.Piece, 1, 0, 1, 0, Product.MaxBasePrice, Now);

        Assert.True(tooLarge.IsFailure);
        Assert.Equal(ProductErrors.BasePriceTooLarge.Code, tooLarge.Error.Code);
        Assert.True(atLimit.IsSuccess);
    }

    [Fact]
    public void Configure_rejects_base_price_above_column_precision()
    {
        Product product = CreateWithCategory();

        Result result = Configure(product, isActive: true, basePrice: 10_000_000_000_000m);

        Assert.True(result.IsFailure);
        Assert.Equal(ProductErrors.BasePriceTooLarge.Code, result.Error.Code);
    }

    [Fact]
    public void Configure_requires_a_category_for_an_active_product()
    {
        Product product = Product.Create("Milk", "milk", "sku-1", ProductUnit.Piece, 1, 0, 1, 0, 1m, Now).Value;

        Result result = Configure(product, isActive: true);

        Assert.True(result.IsFailure);
        Assert.Equal(ProductErrors.ActiveProductRequiresCategory.Code, result.Error.Code);
    }

    [Fact]
    public void Configure_allows_an_inactive_product_without_category()
    {
        Product product = Product.Create("Milk", "milk", "sku-1", ProductUnit.Piece, 1, 0, 1, 0, 1m, Now).Value;

        Result result = Configure(product, isActive: false);

        Assert.True(result.IsSuccess);
        Assert.False(product.IsActive);
    }

    [Fact]
    public void Configure_rejects_activation_after_all_categories_are_removed()
    {
        Product product = CreateWithCategory();
        product.ReplaceCategoryMemberships([]);

        Result result = Configure(product, isActive: true);

        Assert.True(result.IsFailure);
        Assert.Equal(ProductErrors.ActiveProductRequiresCategory.Code, result.Error.Code);
    }

    [Fact]
    public void SetActive_allows_deactivation_without_category()
    {
        Product product = Product.Create("Milk", "milk", "sku-1", ProductUnit.Piece, 1, 0, 1, 0, 1m, Now).Value;

        Result result = product.SetActive(false, Now.AddMinutes(1));

        Assert.True(result.IsSuccess);
        Assert.False(product.IsActive);
    }

    private static Product CreateWithCategory()
    {
        Product product = Product.Create("Milk", "milk", "sku-1", ProductUnit.Piece, 1, 0, 1, 0, 1m, Now).Value;
        product.ReplaceCategoryMemberships([Guid.NewGuid()]);
        return product;
    }

    private static Result Configure(Product product, bool isActive, decimal basePrice = 1m) =>
        product.Configure(
            "Milk",
            "milk",
            null,
            null,
            null,
            null,
            ProductUnit.Piece,
            1,
            0,
            1,
            0,
            basePrice,
            isActive,
            false,
            0,
            null,
            Now);
}
