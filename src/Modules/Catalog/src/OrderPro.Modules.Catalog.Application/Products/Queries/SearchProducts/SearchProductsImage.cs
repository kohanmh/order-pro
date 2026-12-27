using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;

/// <summary>
/// Primary product image for typeahead search: same order as the admin product list.
/// </summary>
internal static class SearchProductsImage
{
    internal const string PrimaryImageApplySql =
        """
        OUTER APPLY (
            SELECT TOP (1) i.[ImagePath]
            FROM [catalog].ProductImages AS i
            WHERE i.ProductId = p.Id
              AND i.IsArchived = 0
            ORDER BY i.IsPrimary DESC, i.SortOrder ASC, i.Id ASC
        ) AS img
        """;

    internal const string LookupSql =
        $"""
        SELECT
            p.[Id]        AS Id,
            p.[Name]      AS Name,
            p.[Sku]       AS Sku,
            p.[Barcode]   AS Barcode,
            p.[BasePrice] AS BasePrice,
            p.[Unit]      AS Unit,
            p.[VendorId]  AS VendorId,
            COALESCE(v.[Name], N'') AS VendorName,
            p.[BrandId] AS BrandId,
            COALESCE(b.[Name], N'') AS BrandName,
            p.[PiecesPerCarton] AS PiecesPerCarton,
            p.[IsActive]  AS IsActive,
            img.[ImagePath] AS ImagePath
        FROM [catalog].[Products] AS p
        LEFT JOIN [pricing].Vendors AS v ON v.[Id] = p.[VendorId]
        LEFT JOIN [catalog].Brands AS b ON b.[Id] = p.[BrandId]
        {PrimaryImageApplySql}
        WHERE p.[Id] IN @Ids;
        """;

    internal const string SearchSql =
        $"""
        SELECT
            p.[Id],
            p.[Name],
            p.[Sku],
            p.[Barcode],
            p.[VendorId],
            COALESCE(v.[Name], N'') AS VendorName,
            p.[BrandId],
            COALESCE(b.[Name], N'') AS BrandName,
            p.[PiecesPerCarton],
            p.[CreatedAtUtc],
            img.[ImagePath]
        FROM [catalog].Products AS p
        LEFT JOIN [pricing].Vendors AS v ON v.[Id] = p.[VendorId]
        LEFT JOIN [catalog].Brands AS b ON b.[Id] = p.[BrandId]
        {PrimaryImageApplySql}
        WHERE {CatalogStorefrontScope.HasActiveCategorySql}
        AND (
            @Search IS NULL
            OR p.Name LIKE '%' + @Search + '%'
            OR p.Sku LIKE '%' + @Search + '%'
            OR p.Barcode LIKE '%' + @Search + '%'
        )
        AND (@VendorId IS NULL OR p.[VendorId] = @VendorId)
        AND (@BrandId IS NULL OR p.[BrandId] = @BrandId)
        AND (
            @CategoryId IS NULL
            OR EXISTS (
                SELECT 1
                FROM [catalog].ProductCategories AS pc
                WHERE pc.ProductId = p.Id AND pc.CategoryId = @CategoryId
            )
        )
        AND
            (
                @CreatedAt IS NULL
                OR p.CreatedAtUtc < @CreatedAt
                OR (
                    p.CreatedAtUtc = @CreatedAt
                    AND p.Id < @Id
                )
            )
        AND
            (
                @CategoryRestricted = 0
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].ProductCategories AS pc
                    WHERE pc.ProductId = p.Id AND pc.CategoryId IN @CategoryIds
                )
            )
        AND
            (
                @VisitorRestricted = 0
                OR p.Id IN @VisitorProductIds
            )
        ORDER BY
            p.CreatedAtUtc DESC,
            p.Id DESC
        OFFSET 0 ROWS
        FETCH NEXT @Take ROWS ONLY;
        """;

    internal static string? ToPublicPath(IStorageProvider storage, string? imagePath) =>
        string.IsNullOrWhiteSpace(imagePath) ? null : storage.ToPublicPath(imagePath);
}
