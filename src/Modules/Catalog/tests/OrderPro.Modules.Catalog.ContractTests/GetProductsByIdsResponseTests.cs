using System.Text.Json;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsByIds;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.ContractTests;

public sealed class GetProductsByIdsResponseTests
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void By_ids_response_keeps_purchase_fields_and_omits_unused_fields()
    {
        var productId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var vendorProductId = Guid.NewGuid();
        var card = new ProductCardResponse
        {
            Id = productId,
            Name = "Product",
            Brand = new BrandCardResponse(Guid.NewGuid(), "Brand", "brand", "Brand Latin", "brand.png", 5, true, true),
            Categories = [new CategoryCardResponse(Guid.NewGuid(), "Category", "category", "category.png", Guid.NewGuid())],
            Images = [new ProductCardImageResponse(Guid.NewGuid(), "product.png", "unused alt", true)],
            Price = 100m,
            CatalogPrice = 100m,
            BasePrice = 100m,
            DiscountPrice = 90m,
            FinalPrice = 90m,
            DiscountPercent = 10m,
            IsActive = true,
            InStock = true,
            MinOrderQuantity = 2,
            ListedVendorBranchId = branchId,
            ListedVendorProductId = vendorProductId,
            ListedPriceSource = "vendor"
        };

        string json = JsonSerializer.Serialize(
            GetProductsByIdsResponse.FromCard(card),
            SerializerOptions);
        using var document = JsonDocument.Parse(json);
        JsonElement response = document.RootElement;

        Assert.Equal(productId.ToString(), response.GetProperty("id").GetString());
        Assert.Equal(90m, response.GetProperty("finalPrice").GetDecimal());
        Assert.Equal(10m, response.GetProperty("discountPercent").GetDecimal());
        Assert.True(response.GetProperty("inStock").GetBoolean());
        Assert.Equal(2, response.GetProperty("minOrderQuantity").GetInt32());
        Assert.Equal(branchId.ToString(), response.GetProperty("vendorBranchId").GetString());
        Assert.Equal(vendorProductId.ToString(), response.GetProperty("vendorProductId").GetString());
        Assert.Equal("vendor", response.GetProperty("priceSource").GetString());

        Assert.False(response.TryGetProperty("catalogPrice", out _));
        Assert.False(response.TryGetProperty("discountPrice", out _));
        Assert.False(response.TryGetProperty("isActive", out _));

        JsonElement brand = response.GetProperty("brand");
        Assert.Equal("Brand", brand.GetProperty("name").GetString());
        Assert.False(brand.TryGetProperty("latinName", out _));
        Assert.False(brand.TryGetProperty("priority", out _));
        Assert.False(brand.TryGetProperty("isFavourite", out _));
        Assert.False(response.GetProperty("categories")[0].TryGetProperty("taxRateId", out _));
        Assert.Equal("product.png", response.GetProperty("images")[0].GetProperty("imagePath").GetString());
        Assert.False(response.GetProperty("images")[0].TryGetProperty("altText", out _));
    }
}
