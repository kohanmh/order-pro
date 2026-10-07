using System.Data.Common;
using System.Text.Json.Serialization;
using Dapper;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Search;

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
    decimal? DiscountedPackPrice);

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
        IReadOnlyList<ProductCardRow> rows)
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

        const string taxSql =
            """
            SELECT [Id], [Percent], [IsDefault], [CreatedAtUtc]
            FROM [catalog].TaxRates
            WHERE [IsActive] = 1
            """;
        List<TaxCardRow> taxes = (await connection.QueryAsync<TaxCardRow>(taxSql)).AsList();
        var taxMap = taxes.ToDictionary(x => x.Id);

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

            decimal taxPercent = ResolveTax(row, assigned, categoryMap, taxMap);
            int firstValid = Product.FirstPackMultiple(row.MinOrderQuantity, row.PackSize);

            BrandCardResponse? brand = null;
            if (row.BrandId.HasValue && brands.TryGetValue(row.BrandId.Value, out BrandCardRow? brandRow))
            {
                brand = new BrandCardResponse(
                    brandRow.Id,
                    brandRow.Name,
                    brandRow.Slug,
                    brandRow.LatinName,
                    brandRow.ImagePath,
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
                    x.Id, x.Name, x.Slug, x.ParentId, x.ImagePath, x.SortOrder, x.TaxRateId, x.IsActive)).ToArray(),
                images.Where(x => x.ProductId == row.Id).Select(x => new ProductImageCardResponse(
                    x.Id, x.ImagePath, x.AltText, x.IsPrimary, x.SortOrder)).ToArray(),
                row.Description,
                row.Unit,
                row.MinOrderQuantity,
                row.MaxOrderQuantity,
                row.PackSize,
                row.PiecesPerCarton,
                firstValid,
                row.BasePrice,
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

    public static HashSet<Guid> Descendants(IReadOnlyList<CategoryTreeRow> categories, string slug)
    {
        CategoryTreeRow? root = categories.SingleOrDefault(x => x.Slug == slug);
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

    private static decimal ResolveTax(
        ProductCardRow product,
        IReadOnlyList<CategoryCardRow> assigned,
        Dictionary<Guid, CategoryCardRow> allCategories,
        IReadOnlyDictionary<Guid, TaxCardRow> activeTaxRates)
    {
        if (product.TaxRateId.HasValue && activeTaxRates.TryGetValue(product.TaxRateId.Value, out TaxCardRow? productRate))
        {
            return productRate.Percent;
        }

        var categoryRates = new Dictionary<Guid, (int Depth, decimal Percent)>();
        foreach (CategoryCardRow assignedCategory in assigned)
        {
            CategoryCardRow? current = assignedCategory;
            var visited = new HashSet<Guid>();
            while (current is not null && visited.Add(current.Id))
            {
                if (current.TaxRateId.HasValue && activeTaxRates.TryGetValue(current.TaxRateId.Value, out TaxCardRow? rate))
                {
                    categoryRates[current.Id] = (HierarchyDepth(current, allCategories), rate.Percent);
                }

                if (!current.ParentId.HasValue || !allCategories.TryGetValue(current.ParentId.Value, out current))
                {
                    break;
                }
            }
        }

        decimal? categoryRate = categoryRates.Values
            .OrderByDescending(x => x.Depth)
            .Select(x => (decimal?)x.Percent)
            .FirstOrDefault();
        if (categoryRate.HasValue)
        {
            return categoryRate.Value;
        }

        return activeTaxRates.Values
            .Where(x => x.IsDefault)
            .OrderBy(x => x.CreatedAtUtc)
            .Select(x => x.Percent)
            .FirstOrDefault();
    }

    private static int HierarchyDepth(CategoryCardRow category, Dictionary<Guid, CategoryCardRow> allCategories)
    {
        int depth = 0;
        CategoryCardRow current = category;
        var visited = new HashSet<Guid> { current.Id };
        while (current.ParentId.HasValue
            && allCategories.TryGetValue(current.ParentId.Value, out CategoryCardRow? parent)
            && visited.Add(parent.Id))
        {
            depth++;
            current = parent;
        }

        return depth;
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

internal sealed record TaxCardRow(Guid Id, decimal Percent, bool IsDefault, DateTime CreatedAtUtc);

internal sealed record ImageCardRow(
    Guid Id,
    Guid ProductId,
    string ImagePath,
    string AltText,
    bool IsPrimary,
    int SortOrder);
