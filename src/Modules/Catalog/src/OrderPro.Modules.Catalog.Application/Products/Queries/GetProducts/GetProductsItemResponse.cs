using System.Text.Json.Serialization;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

public sealed record GetProductsItemResponse
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ProductBrandSummaryResponse? Brand { get; init; }
    public IReadOnlyList<ProductCardImageResponse> Images { get; init; } = [];
    public string DisplayUnit { get; init; } = string.Empty;
    public int MinOrderQuantity { get; init; }
    public int MaxOrderQuantity { get; init; }
    public int PackSize { get; init; }
    public int PiecesPerCarton { get; init; }
    public int FirstValidOrderQuantity { get; init; }
    [JsonPropertyName("price")]
    public decimal Price { get; init; }
    public decimal CatalogPrice { get; init; }
    [JsonPropertyName("basePrice")]
    public decimal BasePrice { get; init; }
    [JsonPropertyName("discountPrice")]
    public decimal DiscountPrice { get; init; }
    [JsonPropertyName("finalPrice")]
    public decimal FinalPrice { get; init; }
    public decimal PackPrice { get; init; }
    public decimal TaxPercent { get; init; }
    [JsonPropertyName("discountPercent")]
    public decimal DiscountPercent { get; init; }
    /// <summary>Maximum scheme discount % (top card badge).</summary>
    [JsonPropertyName("maxMarginPercent")]
    public decimal MaxMarginPercent { get; init; }
    /// <summary>Realized margin % vs list price for this purchase (bottom card badge).</summary>
    [JsonPropertyName("currentMarginPercent")]
    public decimal CurrentMarginPercent { get; init; }
    public bool IsFeatured { get; init; }
    public bool IsWishlisted { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? InStock { get; init; }
    [JsonIgnore]
    public Guid? ListedVendorId { get; init; }

    public static GetProductsItemResponse From(ProductCardResponse card) =>
        new()
        {
            Id = card.Id,
            Name = card.Name,
            Brand = card.Brand is null
                ? null
                : new ProductBrandSummaryResponse(card.Brand.Name, card.Brand.ImagePath),
            Images = card.Images,
            DisplayUnit = card.DisplayUnit,
            MinOrderQuantity = card.MinOrderQuantity,
            MaxOrderQuantity = card.MaxOrderQuantity,
            PackSize = card.PackSize,
            PiecesPerCarton = card.PiecesPerCarton,
            FirstValidOrderQuantity = card.FirstValidOrderQuantity,
            Price = card.Price,
            CatalogPrice = card.CatalogPrice,
            BasePrice = card.BasePrice,
            DiscountPrice = card.DiscountPrice,
            FinalPrice = card.FinalPrice,
            PackPrice = card.PackPrice,
            TaxPercent = card.TaxPercent,
            DiscountPercent = card.DiscountPercent,
            MaxMarginPercent = card.MaxMarginPercent,
            CurrentMarginPercent = card.CurrentMarginPercent,
            IsFeatured = card.IsFeatured,
            IsWishlisted = card.IsWishlisted,
            InStock = card.InStock,
            ListedVendorId = card.ListedVendorId
        };
}
