using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal static class StorefrontScopeSql
{
    internal const string HasActiveCategorySql =
        """
        EXISTS (
            SELECT 1
            FROM [catalog].ProductCategories AS activeLink
            INNER JOIN [catalog].Categories AS activeCategory
                ON activeCategory.Id = activeLink.CategoryId AND activeCategory.IsActive = 1
            WHERE activeLink.ProductId = p.Id
        )
        """;

    internal const string AudienceSql =
        """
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
                            AND par.AudienceId IN @CustomerCategoryIds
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
                            AND par.AudienceId IN @StoreCategoryIds
                    )
                )
            )
        )
        """;

    public static object AudienceParameters(CatalogStorefrontContext? context) =>
        new
        {
            ApplyAudience = context is null ? 0 : 1,
            CustomerCategoryIds = context is null || context.CustomerCategoryIds.Count == 0
                ? new[] { Guid.Empty }
                : context.CustomerCategoryIds.ToArray(),
            StoreCategoryIds = context is null || context.StoreCategoryIds.Count == 0
                ? new[] { Guid.Empty }
                : context.StoreCategoryIds.ToArray()
        };
}
