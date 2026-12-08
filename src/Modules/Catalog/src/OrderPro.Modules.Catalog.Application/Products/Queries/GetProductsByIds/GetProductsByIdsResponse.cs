using System.Text.Json.Serialization;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsByIds;

public sealed record GetProductsByIdsResponse
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public string Sku { get; init; } = string.Empty;
    public string Barcode { get; init; } = string.Empty;
    public GetProductsByIdsBrandResponse? Brand { get; init; }
    public IReadOnlyList<GetProductsByIdsCategoryResponse> Categories { get; init; } = [];
    public IReadOnlyList<GetProductsByIdsImageResponse> Images { get; init; } = [];
    public string Description { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public string DisplayUnit { get; init; } = string.Empty;
    public int MinOrderQuantity { get; init; }
    public int MaxOrderQuantity { get; init; }
    public int PackSize { get; init; }
    public int PiecesPerCarton { get; init; }
    public int FirstValidOrderQuantity { get; init; }
    public int OfferMinimumQuantity { get; init; }
    public decimal Price { get; init; }
    public decimal BasePrice { get; init; }
    public decimal FinalPrice { get; init; }
    public decimal PackPrice { get; init; }
    public decimal TaxPercent { get; init; }
    public decimal DiscountPercent { get; init; }
    public decimal MaxMarginPercent { get; init; }
    public decimal CurrentMarginPercent { get; init; }
    public bool IsFeatured { get; init; }
    public bool IsWishlisted { get; init; }
    public bool? InStock { get; init; }
    public ProductAccessRequestState? AccessRequestState { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ProductStockAlertState StockAlertState { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ProductActionState? ProductActionState => CatalogProductAction.Resolve(AccessRequestState, InStock, StockAlertState);
    public Guid? VendorId { get; init; }
    public Guid? VendorBranchId { get; init; }
    public Guid? VendorProductId { get; init; }
    public Guid? PriceId { get; init; }
    public string PriceSource { get; init; } = string.Empty;
    public DateTime? PriceValidFromUtc { get; init; }
    public DateTime? PriceValidUntilUtc { get; init; }

    public static GetProductsByIdsResponse FromCard(
        ProductCardResponse card,
        bool storeScoped = false,
        ProductStockAlertState stockAlertState = ProductStockAlertState.NotApplicable) => new()
    {
        Id = card.Id,
        Name = card.Name,
        Slug = card.Slug,
        Sku = card.Sku,
        Barcode = card.Barcode,
        Brand = card.Brand is { } brand
            ? new GetProductsByIdsBrandResponse(brand.Id, brand.Name, brand.Slug, brand.ImagePath)
            : null,
        Categories = card.Categories.Select(category => new GetProductsByIdsCategoryResponse(
            category.Id, category.Name, category.Slug, category.ImagePath)).ToArray(),
        Images = card.Images.Select(image => new GetProductsByIdsImageResponse(
            image.Id, image.ImagePath, image.IsPrimary)).ToArray(),
        Description = card.Description,
        Unit = card.Unit,
        DisplayUnit = card.DisplayUnit,
        MinOrderQuantity = card.MinOrderQuantity,
        MaxOrderQuantity = card.MaxOrderQuantity,
        PackSize = card.PackSize,
        PiecesPerCarton = card.PiecesPerCarton,
        FirstValidOrderQuantity = card.FirstValidOrderQuantity,
        OfferMinimumQuantity = card.OfferMinimumQuantity,
        Price = card.Price,
        BasePrice = card.BasePrice,
        FinalPrice = card.FinalPrice,
        PackPrice = card.PackPrice,
        TaxPercent = card.TaxPercent,
        DiscountPercent = card.DiscountPercent,
        MaxMarginPercent = card.MaxMarginPercent,
        CurrentMarginPercent = card.CurrentMarginPercent,
        IsFeatured = card.IsFeatured,
        IsWishlisted = card.IsWishlisted,
        InStock = card.InStock,
        AccessRequestState = storeScoped ? ProductAccessRequestState.Active : null,
        StockAlertState = stockAlertState,
        VendorId = card.VendorId,
        VendorBranchId = card.VendorBranchId,
        VendorProductId = card.VendorProductId,
        PriceId = card.PriceId,
        PriceSource = card.PriceSource,
        PriceValidFromUtc = card.PriceValidFromUtc,
        PriceValidUntilUtc = card.PriceValidUntilUtc
    };
}

public sealed record GetProductsByIdsBrandResponse(Guid Id, string Name, string Slug, string ImagePath);

public sealed record GetProductsByIdsCategoryResponse(Guid Id, string Name, string Slug, string ImagePath);

public sealed record GetProductsByIdsImageResponse(Guid Id, string ImagePath, bool IsPrimary);
