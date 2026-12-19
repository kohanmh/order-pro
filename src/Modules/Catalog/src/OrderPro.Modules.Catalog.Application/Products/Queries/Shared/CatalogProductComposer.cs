using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using System.Data.Common;
using System.Text.Json.Serialization;
using Dapper;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

public sealed record ProductCardResponse
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public string Sku { get; init; } = string.Empty;
    public string Barcode { get; init; } = string.Empty;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public BrandCardResponse? Brand { get; init; }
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
    public int OfferMinimumQuantity { get; init; }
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
    internal bool HasTimedDiscount { get; init; }
    /// <summary>Maximum scheme discount % (top card badge).</summary>
    [JsonPropertyName("maxMarginPercent")]
    public decimal MaxMarginPercent { get; init; }
    /// <summary>Realized margin % vs list price for this purchase (bottom card badge).</summary>
    [JsonPropertyName("currentMarginPercent")]
    public decimal CurrentMarginPercent { get; init; }
    /// <summary>complete when discount preview succeeded; failed when calculation could not run.</summary>
    [JsonPropertyName("discountCalculationStatus")]
    public string DiscountCalculationStatus { get; init; } = "complete";
    public bool IsActive { get; init; }
    public bool IsFeatured { get; init; }
    public bool IsWishlisted { get; init; }
    public ProductAccessRequestState AccessRequestState { get; init; } = ProductAccessRequestState.ActivationRequired;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ProductStockAlertState StockAlertState { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool? InStock { get; init; } = false;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ProductActionState? ProductActionState => CatalogProductAction.Resolve(AccessRequestState, InStock, StockAlertState);
    [JsonIgnore]
    public Guid? ListedVendorId { get; init; }
    [JsonIgnore]
    public Guid? ListedVendorBranchId { get; init; }
    [JsonIgnore]
    public Guid? ListedVendorProductId { get; init; }
    [JsonIgnore]
    public Guid? ListedPriceId { get; init; }
    [JsonIgnore]
    public string ListedPriceSource { get; init; } = string.Empty;
    [JsonIgnore]
    public DateTime? ListedPriceValidFromUtc { get; init; }
    [JsonIgnore]
    public DateTime? ListedPriceValidUntilUtc { get; init; }
    internal Guid? OwnerVendorId { get; init; }
    public Guid? VendorId => OwnerVendorId ?? ListedVendorId;
    public Guid? VendorBranchId => ListedVendorBranchId;
    public Guid? VendorProductId => ListedVendorProductId;
    public Guid? PriceId => ListedPriceId;
    public string PriceSource => ListedPriceSource;
    public DateTime? PriceValidFromUtc => ListedPriceValidFromUtc;
    public DateTime? PriceValidUntilUtc => ListedPriceValidUntilUtc;
}

public sealed record BrandCardResponse(
    Guid Id,
    string Name,
    string Slug,
    string LatinName,
    string ImagePath,
    int Priority,
    [property: JsonIgnore]
    bool IsActive,
    bool IsFavourite);

public sealed record CategoryCardResponse(
    Guid Id,
    string Name,
    string Slug,
    string ImagePath,
    Guid? TaxRateId);

public sealed record ProductCardImageResponse(
    Guid Id,
    string ImagePath,
    string AltText,
    bool IsPrimary);

public sealed record ProductImageCardResponse(
    Guid Id,
    string ImagePath,
    string AltText,
    bool IsPrimary,
    int SortOrder);

internal static class CatalogProductComposer
{
    internal const string CardColumns =
        """
        p.[Id],
        p.[Name],
        p.[Slug],
        p.[Sku],
        p.[Barcode],
        p.[BrandId],
        p.[TaxRateId],
        p.[Description],
        p.[Unit],
        p.[MinOrderQuantity],
        p.[MaxOrderQuantity],
        p.[PackSize],
        p.[PiecesPerCarton],
        p.[BasePrice],
        p.[IsActive],
        p.[IsFeatured],
        p.[SortOrder],
        p.[UpdatedAtUtc],
        p.[VendorID]
        """;

    private const string ByIdsCardColumns =
        """
        p.[Id],
        p.[Name],
        p.[Slug],
        p.[Sku],
        p.[Barcode],
        p.[BrandId],
        p.[TaxRateId],
        p.[Description],
        p.[Unit],
        p.[MinOrderQuantity],
        p.[MaxOrderQuantity],
        p.[PackSize],
        p.[PiecesPerCarton],
        p.[BasePrice],
        CONVERT(bit, 1) AS [IsActive],
        p.[IsFeatured],
        0 AS [SortOrder],
        CONVERT(datetime2, '00010101', 112) AS [UpdatedAtUtc],
        p.[VendorID]
        """;

    public static async Task<IReadOnlyList<ProductCardRow>> LoadActiveByIdsAsync(
        DbConnection connection,
        IReadOnlyCollection<Guid> ids,
        bool compactForByIds = false,
        bool requireActiveCategory = true,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        const string whereSql = "WHERE p.IsActive = 1 AND p.Id IN @Ids AND (@RequireActiveCategory = 0 OR "
            + CatalogStorefrontScope.HasActiveCategorySql + ")";
        const string fullSql =
            $"""
            SELECT
                {CardColumns}
            FROM [catalog].Products AS p
            {whereSql}
            """;
        const string compactSql =
            $"""
            SELECT
                {ByIdsCardColumns}
            FROM [catalog].Products AS p
            {whereSql}
            """;

        return (await connection.QueryAsync<ProductCardRow>(new CommandDefinition(
            compactForByIds ? compactSql : fullSql,
            new { Ids = ids, RequireActiveCategory = requireActiveCategory }, cancellationToken: cancellationToken))).AsList();
    }

    public static async Task<IReadOnlyList<ProductCardResponse>> ComposeAsync(
        DbConnection connection,
        Guid userId,
        IReadOnlyList<ProductCardRow> rows,
        IStorageProvider storage,
        bool compactForByIds = false,
        CancellationToken cancellationToken = default)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. rows.Select(x => x.Id)];
        Guid[] brandIds = [.. rows.Where(x => x.BrandId.HasValue).Select(x => x.BrandId!.Value).Distinct()];

        Dictionary<Guid, BrandCardRow> brands = [];
        if (brandIds.Length > 0)
        {
            const string fullBrandSql =
                """
                SELECT [Id], [Name], [Slug], [LatinName], [ImagePath], [Priority], [IsActive], [IsFavourite]
                FROM [catalog].Brands
                WHERE Id IN @Ids
                """;
            const string compactBrandSql =
                """
                SELECT [Id], [Name], [Slug], '' AS [LatinName], [ImagePath], 0 AS [Priority],
                       CONVERT(bit, 0) AS [IsActive], CONVERT(bit, 0) AS [IsFavourite]
                FROM [catalog].Brands
                WHERE Id IN @Ids
                """;
            IEnumerable<BrandCardRow> brandRows = await connection.QueryAsync<BrandCardRow>(new CommandDefinition(
                compactForByIds ? compactBrandSql : fullBrandSql,
                new { Ids = brandIds }, cancellationToken: cancellationToken));
            brands = brandRows.ToDictionary(x => x.Id);
        }

        const string linkSql =
            """
            SELECT ProductId, CategoryId
            FROM [catalog].ProductCategories
            WHERE ProductId IN @Ids
            """;
        List<ProductCategoryRow> links = (await connection.QueryAsync<ProductCategoryRow>(new CommandDefinition(linkSql, new { Ids = ids }, cancellationToken: cancellationToken))).AsList();

        const string fullCategorySql =
            """
            SELECT Id, Name, Slug, ParentId, ImagePath, SortOrder, TaxRateId, IsActive
            FROM [catalog].Categories
            """;
        const string compactCategorySql =
            """
            SELECT Id, Name, Slug, ParentId, ImagePath, 0 AS SortOrder, TaxRateId, IsActive
            FROM [catalog].Categories
            """;
        List<CategoryCardRow> allCategories = (await connection.QueryAsync<CategoryCardRow>(new CommandDefinition(
            compactForByIds ? compactCategorySql : fullCategorySql, cancellationToken: cancellationToken))).AsList();
        var categoryMap = allCategories.ToDictionary(x => x.Id);
        var taxCategories = allCategories.ToDictionary(
            x => x.Id,
            x => new TaxCategoryNode(x.Id, x.Name, x.ParentId, x.TaxRateId, x.IsActive));

        const string taxSql =
            """
            SELECT [Id], [Name], [Percent], [IsDefault], [IsActive], [CreatedAtUtc]
            FROM [catalog].TaxRates
            WHERE [IsActive] = 1
            """;
        var taxMap = (await connection.QueryAsync<TaxRateCandidate>(new CommandDefinition(taxSql, cancellationToken: cancellationToken))).ToDictionary(x => x.Id);

        const string fullImageSql =
            """
            SELECT [Id], [ProductId], [ImagePath], [AltText], [IsPrimary], [SortOrder]
            FROM [catalog].ProductImages
            WHERE [ProductId] IN @Ids AND [IsArchived] = 0
            ORDER BY [SortOrder] ASC
            """;
        const string compactImageSql =
            """
            SELECT [Id], [ProductId], [ImagePath], '' AS [AltText], [IsPrimary], 0 AS [SortOrder]
            FROM [catalog].ProductImages AS image
            WHERE [ProductId] IN @Ids AND [IsArchived] = 0
            ORDER BY image.[SortOrder] ASC
            """;
        List<ImageCardRow> images = (await connection.QueryAsync<ImageCardRow>(new CommandDefinition(
            compactForByIds ? compactImageSql : fullImageSql,
            new { Ids = ids }, cancellationToken: cancellationToken))).AsList();

        HashSet<Guid> wished = [];
        if (userId != Guid.Empty)
        {
            const string wishSql =
                """
                SELECT ProductId
                FROM [catalog].WishlistItems
                WHERE UserId = @UserId AND ProductId IN @Ids
                """;
            IEnumerable<Guid> wishRows = await connection.QueryAsync<Guid>(new CommandDefinition(wishSql, new { UserId = userId, Ids = ids }, cancellationToken: cancellationToken));
            wished = wishRows.ToHashSet();
        }

        return rows.Select(row =>
        {
            var assigned = links
                .Where(x => x.ProductId == row.Id && categoryMap.ContainsKey(x.CategoryId) && categoryMap[x.CategoryId].IsActive)
                .Select(x => categoryMap[x.CategoryId])
                .ToList();

            decimal taxPercent = TaxPolicy.Resolve(
                row.TaxRateId,
                assigned.Select(x => x.Id),
                taxCategories,
                taxMap)?.Rate.Percent ?? 0m;
            int packSize = Math.Max(1, row.PackSize);
            int firstValid = Product.FirstPackMultiple(row.MinOrderQuantity, packSize);
            ProductDisplayPrices prices = ProductDisplayPricing.Compute(row.BasePrice, taxPercent, 0m);

            BrandCardResponse? brand = null;
            if (row.BrandId.HasValue && brands.TryGetValue(row.BrandId.Value, out BrandCardRow? brandRow))
            {
                brand = new BrandCardResponse(
                    brandRow.Id,
                    brandRow.Name,
                    brandRow.Slug,
                    brandRow.LatinName,
                    storage.ToPublicPath(brandRow.ImagePath),
                    brandRow.Priority,
                    brandRow.IsActive,
                    brandRow.IsFavourite);
            }

            return new ProductCardResponse
            {
                Id = row.Id,
                OwnerVendorId = row.VendorId,
                Name = row.Name,
                Slug = row.Slug,
                Sku = row.Sku,
                Barcode = row.Barcode,
                Brand = brand,
                Categories = assigned.Select(x => new CategoryCardResponse(
                    x.Id, x.Name, x.Slug, storage.ToPublicPath(x.ImagePath), x.TaxRateId)).ToArray(),
                Images = images.Where(x => x.ProductId == row.Id).Select(x => new ProductCardImageResponse(
                    x.Id, storage.ToPublicPath(x.ImagePath), x.AltText, x.IsPrimary)).ToArray(),
                Description = row.Description,
                Unit = row.Unit,
                DisplayUnit = ProductUnitDisplay.ToFa(row.Unit),
                MinOrderQuantity = row.MinOrderQuantity,
                MaxOrderQuantity = row.MaxOrderQuantity,
                PackSize = packSize,
                PiecesPerCarton = row.PiecesPerCarton,
                FirstValidOrderQuantity = firstValid,
                Price = prices.Price,
                CatalogPrice = row.BasePrice,
                BasePrice = prices.BasePrice,
                DiscountPrice = prices.DiscountPrice,
                FinalPrice = prices.FinalPrice,
                PackPrice = prices.BasePrice * packSize,
                TaxPercent = taxPercent,
                DiscountPercent = 0m,
                IsActive = row.IsActive,
                IsFeatured = row.IsFeatured,
                IsWishlisted = wished.Contains(row.Id)
            };
        }).ToArray();
    }

    public static HashSet<Guid> Descendants(IReadOnlyList<CategoryTreeRow> categories, string category)
    {
        CategoryTreeRow? root = ResolveCategory(categories, category);
        if (root is null)
        {
            return [];
        }

        var result = new HashSet<Guid> { root.Id };
        while (true)
        {
            int added = categories
                .Where(x => x.ParentId.HasValue && result.Contains(x.ParentId.Value))
                .Select(x => x.Id)
                .Count(result.Add);
            if (added == 0)
            {
                return result;
            }
        }
    }

    public static string SearchName(string term) => PersianSearchNormalizer.NormalizeCollapsed(term);

    private static CategoryTreeRow? ResolveCategory(IReadOnlyList<CategoryTreeRow> categories, string category)
    {
        if (Guid.TryParse(category, out Guid id))
        {
            return categories.SingleOrDefault(x => x.Id == id);
        }

        return categories.SingleOrDefault(x =>
            string.Equals(x.Slug, category, StringComparison.OrdinalIgnoreCase));
    }
}

internal sealed record ProductCardRow(
    Guid Id,
    string Name,
    string Slug,
    string Sku,
    string Barcode,
    Guid? BrandId,
    Guid? TaxRateId,
    string Description,
    string Unit,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    int PiecesPerCarton,
    decimal BasePrice,
    bool IsActive,
    bool IsFeatured,
    int SortOrder,
    DateTime UpdatedAtUtc,
    Guid? VendorId);

internal sealed record BrandCardRow(
    Guid Id,
    string Name,
    string Slug,
    string LatinName,
    string ImagePath,
    int Priority,
    bool IsActive,
    bool IsFavourite);

internal sealed record CategoryCardRow(
    Guid Id,
    string Name,
    string Slug,
    Guid? ParentId,
    string ImagePath,
    int SortOrder,
    Guid? TaxRateId,
    bool IsActive);

internal sealed record CategoryTreeRow(Guid Id, Guid? ParentId, string Slug, bool IsActive = true)
{
    public CategoryTreeRow() : this(Guid.Empty, null, string.Empty)
    {
    }
}

internal sealed record ProductCategoryRow(Guid ProductId, Guid CategoryId);

internal sealed record ImageCardRow(
    Guid Id,
    Guid ProductId,
    string ImagePath,
    string AltText,
    bool IsPrimary,
    int SortOrder);
