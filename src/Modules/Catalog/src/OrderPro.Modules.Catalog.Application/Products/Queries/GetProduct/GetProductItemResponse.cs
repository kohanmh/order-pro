using System.Text.Json.Serialization;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProduct;

/// <summary>
/// Storefront detail for <c>GET catalog/products/{id}</c>.
/// </summary>
public sealed record GetProductItemResponse
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public string Sku { get; init; } = string.Empty;
    public string Barcode { get; init; } = string.Empty;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ProductBrandSummaryResponse? Brand { get; init; }
    public IReadOnlyList<CategoryCardResponse> Categories { get; init; } = [];
    public IReadOnlyList<ProductCardImageResponse> Images { get; init; } = [];
    public string Description { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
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
    [JsonPropertyName("maxMarginPercent")]
    public decimal MaxMarginPercent { get; init; }
    [JsonPropertyName("currentMarginPercent")]
    public decimal CurrentMarginPercent { get; init; }
    public bool IsActive { get; init; }
    public bool IsFeatured { get; init; }
    public bool IsWishlisted { get; init; }
    public ProductAccessRequestState AccessRequestState { get; init; } = ProductAccessRequestState.Active;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ProductStockAlertState StockAlertState { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? InStock { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ProductActionState? ProductActionState => CatalogProductAction.Resolve(AccessRequestState, InStock, StockAlertState);
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public Guid? VendorId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ProductVendorSummaryResponse? Vendor { get; init; }
    public Guid? VendorBranchId { get; init; }
    public Guid? VendorProductId { get; init; }
    public Guid? PriceId { get; init; }
    public string PriceSource { get; init; } = string.Empty;
    public DateTime? PriceValidFromUtc { get; init; }
    public DateTime? PriceValidUntilUtc { get; init; }
    [JsonIgnore]
    public Guid? ListedVendorId { get; init; }

    public static GetProductItemResponse From(
        ProductCardResponse card,
        ProductAccessRequestState accessRequestState = ProductAccessRequestState.Active,
        ProductStockAlertState stockAlertState = ProductStockAlertState.NotApplicable,
        ProductVendorSummaryResponse? vendor = null) =>
        new()
        {
            Id = card.Id,
            Name = card.Name,
            Slug = card.Slug,
            Sku = card.Sku,
            Barcode = card.Barcode,
            Brand = card.Brand is null
                ? null
                : new ProductBrandSummaryResponse(card.Brand.Name, card.Brand.ImagePath),
            Categories = card.Categories,
            Images = card.Images,
            Description = card.Description,
            Unit = card.Unit,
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
            IsActive = card.IsActive,
            IsFeatured = card.IsFeatured,
            IsWishlisted = card.IsWishlisted,
            AccessRequestState = accessRequestState,
            StockAlertState = stockAlertState,
            InStock = card.InStock,
            VendorId = card.ListedVendorId ?? vendor?.Id,
            Vendor = vendor,
            VendorBranchId = card.ListedVendorBranchId,
            VendorProductId = card.ListedVendorProductId,
            PriceId = card.ListedPriceId,
            PriceSource = card.ListedPriceSource,
            PriceValidFromUtc = card.ListedPriceValidFromUtc,
            PriceValidUntilUtc = card.ListedPriceValidUntilUtc,
            ListedVendorId = card.ListedVendorId
        };
}
