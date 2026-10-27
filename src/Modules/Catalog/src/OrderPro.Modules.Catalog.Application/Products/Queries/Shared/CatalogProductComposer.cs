using System.Data.Common;
using System.Text.Json.Serialization;
using Dapper;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.Modules.Catalog.Domain.TaxRates;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

public sealed record ProductCardResponse(
    Guid Id,
    string Name,
    string Slug,
    string Sku,
    string Barcode,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    BrandCardResponse? Brand,
    IReadOnlyList<CategoryCardResponse> Categories,
    IReadOnlyList<ProductImageCardResponse> Images,
    string Description,
    string Unit,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    int PiecesPerCarton,
    int FirstValidOrderQuantity,
    decimal BasePrice,
    decimal ConsumerPrice,
    decimal PackPrice,
    decimal TaxPercent,
    bool IsActive,
    bool IsFeatured,
    int SortOrder,
    bool IsWishlisted,
    DateTime UpdatedAtUtc,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    decimal? DiscountedPrice,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    decimal? DiscountedPackPrice,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    bool? InStock = null);

public sealed record BrandCardResponse(
    Guid Id,
    string Name,
    string Slug,
    string LatinName,
    string ImagePath,
    int Priority,
    bool IsActive,
    bool IsFavourite);

public sealed record CategoryCardResponse(
    Guid Id,
    string Name,
    string Slug,
    Guid? ParentId,
    string ImagePath,
    int SortOrder,
    Guid? TaxRateId,
    bool IsActive);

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
        p.[ConsumerPrice],
        p.[IsActive],
        p.[IsFeatured],
        p.[SortOrder],
        p.[UpdatedAtUtc]
        """;

    public static async Task<IReadOnlyList<ProductCardRow>> LoadActiveByIdsAsync(
        DbConnection connection,
        IReadOnlyCollection<Guid> ids)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        string sql =
            $"""
            SELECT
                {CardColumns}
            FROM [catalog].Products AS p
            WHERE p.IsActive = 1 AND p.Id IN @Ids
            """;

        return (await connection.QueryAsync<ProductCardRow>(sql, new { Ids = ids })).AsList();
    }

    public static async Task<IReadOnlyList<ProductCardResponse>> ComposeAsync(
        DbConnection connection,
        Guid userId,
        IReadOnlyList<ProductCardRow> rows,
        IStorageProvider storage)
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
            const string brandSql =
                """
                SELECT [Id], [Name], [Slug], [LatinName], [ImagePath], [Priority], [IsActive], [IsFavourite]
                FROM [catalog].Brands
                WHERE Id IN @Ids
                """;
            IEnumerable<BrandCardRow> brandRows = await connection.QueryAsync<BrandCardRow>(brandSql, new { Ids = brandIds });
            brands = brandRows.ToDictionary(x => x.Id);
        }

        const string linkSql =
            """
            SELECT ProductId, CategoryId
            FROM [catalog].ProductCategories
            WHERE ProductId IN @Ids
            """;
        List<ProductCategoryRow> links = (await connection.QueryAsync<ProductCategoryRow>(linkSql, new { Ids = ids })).AsList();

        const string categorySql =
            """
            SELECT Id, Name, Slug, ParentId, ImagePath, SortOrder, TaxRateId, IsActive
            FROM [catalog].Categories
            """;
        List<CategoryCardRow> allCategories = (await connection.QueryAsync<CategoryCardRow>(categorySql)).AsList();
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
        var taxMap = (await connection.QueryAsync<TaxRateCandidate>(taxSql)).ToDictionary(x => x.Id);

        const string imageSql =
            """
            SELECT [Id], [ProductId], [ImagePath], [AltText], [IsPrimary], [SortOrder]
            FROM [catalog].ProductImages
            WHERE [ProductId] IN @Ids AND [IsArchived] = 0
            ORDER BY [SortOrder] ASC
            """;
        List<ImageCardRow> images = (await connection.QueryAsync<ImageCardRow>(imageSql, new { Ids = ids })).AsList();

        HashSet<Guid> wished = [];
        if (userId != Guid.Empty)
        {
            const string wishSql =
                """
                SELECT ProductId
                FROM [catalog].WishlistItems
                WHERE UserId = @UserId AND ProductId IN @Ids
                """;
            IEnumerable<Guid> wishRows = await connection.QueryAsync<Guid>(wishSql, new { UserId = userId, Ids = ids });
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
            int firstValid = Product.FirstPackMultiple(row.MinOrderQuantity, row.PackSize);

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

            return new ProductCardResponse(
                row.Id,
                row.Name,
                row.Slug,
                row.Sku,
                row.Barcode,
                brand,
                assigned.Select(x => new CategoryCardResponse(
                    x.Id, x.Name, x.Slug, x.ParentId, storage.ToPublicPath(x.ImagePath), x.SortOrder, x.TaxRateId, x.IsActive)).ToArray(),
                images.Where(x => x.ProductId == row.Id).Select(x => new ProductImageCardResponse(
                    x.Id, storage.ToPublicPath(x.ImagePath), x.AltText, x.IsPrimary, x.SortOrder)).ToArray(),
                row.Description,
                row.Unit,
                row.MinOrderQuantity,
                row.MaxOrderQuantity,
                row.PackSize,
                row.PiecesPerCarton,
                firstValid,
                row.BasePrice,
                row.ConsumerPrice,
                row.BasePrice * row.PackSize,
                taxPercent,
                row.IsActive,
                row.IsFeatured,
                row.SortOrder,
                wished.Contains(row.Id),
                row.UpdatedAtUtc,
                null,
                null);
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
    decimal ConsumerPrice,
    bool IsActive,
    bool IsFeatured,
    int SortOrder,
    DateTime UpdatedAtUtc);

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

internal sealed record CategoryTreeRow(Guid Id, Guid? ParentId, string Slug);

internal sealed record ProductCategoryRow(Guid ProductId, Guid CategoryId);

internal sealed record ImageCardRow(
    Guid Id,
    Guid ProductId,
    string ImagePath,
    string AltText,
    bool IsPrimary,
    int SortOrder);
