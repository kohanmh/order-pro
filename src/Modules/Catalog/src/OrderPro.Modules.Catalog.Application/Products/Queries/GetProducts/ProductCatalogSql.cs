using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

internal static class ProductCatalogSql
{
    internal const string BaseSqlWithoutCategory =
        $"""
        FROM [catalog].Products AS p
        WHERE p.IsActive = 1
            AND p.VendorID <> '00000000-0000-0000-0000-000000000000'
            AND {CatalogStorefrontScope.HasActiveCategorySql}
            AND (
                @HasSearch = 0
                OR p.Sku LIKE @SkuPrefix + '%'
                OR p.Barcode LIKE @BarcodePrefix + '%'
                OR p.SearchName LIKE @Normalized + '%'
                OR (@UseContains = 1 AND p.SearchName LIKE '%' + @Normalized + '%')
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].Brands AS b
                    WHERE b.Id = p.BrandId
                        AND b.IsActive = 1
                        AND (
                            b.Name LIKE @RawTerm + '%'
                            OR b.SearchName LIKE @Normalized + '%'
                        )
                )
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].ProductCategories AS pc
                    INNER JOIN [catalog].Categories AS c ON c.Id = pc.CategoryId
                    WHERE pc.ProductId = p.Id
                        AND c.IsActive = 1
                        AND (
                            c.Name LIKE @RawTerm + '%'
                            OR c.SearchName LIKE @Normalized + '%'
                        )
                )
            )
            AND (
                @HasBrandIds = 0
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].Brands AS b
                    WHERE b.Id = p.BrandId AND b.IsActive = 1
                        AND b.Id IN (
                            SELECT selected.Id FROM OPENJSON(@BrandIds) WITH (Id uniqueidentifier '$') AS selected
                        )
                )
            )
            AND (
                @HasVendorIds = 0
                OR p.VendorID IN (
                    SELECT selected.Id FROM OPENJSON(@VendorIds) WITH (Id uniqueidentifier '$') AS selected
                )
            )
            AND (
                @HasVisitorProducts = 0
                OR p.Id IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@VisitorProductIds))
            )
            AND (
                @HasSection = 0
                OR p.Id IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@SectionProductIds))
            )
            AND (
                @HasDiscountedSection = 0
                OR p.Id IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@DiscountedProductIds))
            )
            AND (
                @ApplyAudience = 0
                OR (
                    (
                        NOT EXISTS (
                            SELECT 1
                            FROM [catalog].ProductAudienceRestrictions AS par
                            WHERE par.ProductId = p.Id AND par.Kind = N'CustomerCategory'
                        )
                        OR EXISTS (
                            SELECT 1
                            FROM [catalog].ProductAudienceRestrictions AS par
                            WHERE par.ProductId = p.Id
                                AND par.Kind = N'CustomerCategory'
                                AND par.AudienceId IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@CustomerCategoryIds))
                        )
                    )
                    AND (
                        NOT EXISTS (
                            SELECT 1
                            FROM [catalog].ProductAudienceRestrictions AS par
                            WHERE par.ProductId = p.Id AND par.Kind = N'StoreCategory'
                        )
                        OR EXISTS (
                            SELECT 1
                            FROM [catalog].ProductAudienceRestrictions AS par
                            WHERE par.ProductId = p.Id
                                AND par.Kind = N'StoreCategory'
                                AND par.AudienceId IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@StoreCategoryIds))
                        )
                    )
                )
            )
        """;

    internal const string CategoryFilterSql =
        """
            AND (
                @HasCategory = 0
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].ProductCategories AS pc
                    WHERE pc.ProductId = p.Id
                        AND pc.CategoryId IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@CategoryIds))
                )
            )
        """;

    internal const string BaseSql = BaseSqlWithoutCategory + CategoryFilterSql;

    internal const string VerifiedIdsBaseSql =
        """
        FROM [catalog].Products AS p
        WHERE p.IsActive = 1
            AND p.VendorID <> '00000000-0000-0000-0000-000000000000'
            AND p.Id IN (
                SELECT allowed.Id
                FROM OPENJSON(@StoreBranchProductIds)
                    WITH (Id uniqueidentifier '$') AS allowed
            )
        """;

    internal const string StoreBranchProductsSql =
        """
            AND p.Id IN (
                SELECT allowed.Id
                FROM OPENJSON(@StoreBranchProductIds)
                    WITH (Id uniqueidentifier '$') AS allowed
            )
        """;

    internal const string ScopedBaseSql = BaseSql + StoreBranchProductsSql;

    internal const string ProductColumns =
        $"""
        p.[Id] AS {nameof(GetProductsRow.Id)},
        p.[Name] AS {nameof(GetProductsRow.Name)},
        p.[BrandId] AS {nameof(GetProductsRow.BrandId)},
        p.[TaxRateId] AS {nameof(GetProductsRow.TaxRateId)},
        p.[Unit] AS {nameof(GetProductsRow.Unit)},
        p.[MinOrderQuantity] AS {nameof(GetProductsRow.MinOrderQuantity)},
        p.[MaxOrderQuantity] AS {nameof(GetProductsRow.MaxOrderQuantity)},
        p.[PackSize] AS {nameof(GetProductsRow.PackSize)},
        p.[PiecesPerCarton] AS {nameof(GetProductsRow.PiecesPerCarton)},
        p.[BasePrice] AS {nameof(GetProductsRow.BasePrice)},
        p.[IsActive] AS {nameof(GetProductsRow.IsActive)},
        p.[IsFeatured] AS {nameof(GetProductsRow.IsFeatured)},
        p.[SortOrder] AS {nameof(GetProductsRow.SortOrder)},
        p.[UpdatedAtUtc] AS {nameof(GetProductsRow.UpdatedAtUtc)},
        p.[VendorID] AS {nameof(GetProductsRow.VendorId)}
        """;

    internal const string ScopedLightSql =
        "SELECT p.[Id] AS " + nameof(StorefrontOrderRow.Id)
        + ", p.[Name] AS " + nameof(StorefrontOrderRow.Name)
        + ", p.[BasePrice] AS " + nameof(StorefrontOrderRow.BasePrice)
        + ", p.[MinOrderQuantity] AS " + nameof(StorefrontOrderRow.MinOrderQuantity)
        + ", p.[PackSize] AS " + nameof(StorefrontOrderRow.PackSize)
        + ", p.[MaxOrderQuantity] AS " + nameof(StorefrontOrderRow.MaxOrderQuantity)
        + " " + ScopedBaseSql + ";";

    internal const string VerifiedLightSql =
        "SELECT p.[Id] AS " + nameof(StorefrontOrderRow.Id)
        + ", p.[Name] AS " + nameof(StorefrontOrderRow.Name)
        + ", p.[BasePrice] AS " + nameof(StorefrontOrderRow.BasePrice)
        + ", p.[MinOrderQuantity] AS " + nameof(StorefrontOrderRow.MinOrderQuantity)
        + ", p.[PackSize] AS " + nameof(StorefrontOrderRow.PackSize)
        + ", p.[MaxOrderQuantity] AS " + nameof(StorefrontOrderRow.MaxOrderQuantity)
        + " " + VerifiedIdsBaseSql + ";";

    internal const string ScopedDataSql =
        "SELECT " + ProductColumns + " " + ScopedBaseSql
        + " ORDER BY p.[Name] ASC, p.[Id] ASC"
        + " OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";

    internal const string VerifiedDataSql =
        "SELECT " + ProductColumns + " " + VerifiedIdsBaseSql
        + " ORDER BY p.[Name] ASC, p.[Id] ASC"
        + " OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";
}
