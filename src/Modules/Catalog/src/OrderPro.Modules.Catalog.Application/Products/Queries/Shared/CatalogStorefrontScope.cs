using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.Products;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal sealed record CatalogStorefrontContext(
    Guid CustomerId,
    Guid StoreId,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds);

/// <summary>
/// Resolves customer/store audience for catalog storefront reads (Python filter_catalog_products parity).
/// When <see cref="CatalogStorefrontContext.StoreId"/> is set, the store must belong to the customer.
/// </summary>
internal static class CatalogStorefrontScope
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

    public static async Task<Result<CatalogStorefrontContext?>> ResolveAsync(
        ICustomerStoreAccessApi customerApi,
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        if (storeId == Guid.Empty)
        {
            return Result.Success<CatalogStorefrontContext?>(null);
        }

        if (customerId == Guid.Empty)
        {
            return Result.Failure<CatalogStorefrontContext?>(ProductErrors.StoreUnavailable);
        }

        CustomerStorefrontAudienceLookup lookup = await customerApi.GetStorefrontAudienceAsync(
            userId,
            customerId,
            storeId,
            cancellationToken);
        if (lookup.Status == CustomerStorefrontAudienceStatus.CustomerNotFound)
        {
            return Result.Failure<CatalogStorefrontContext?>(ProductErrors.CustomerNotFound(customerId));
        }

        if (lookup.Status == CustomerStorefrontAudienceStatus.Unavailable)
        {
            return Result.Failure<CatalogStorefrontContext?>(HomepageSectionErrors.AudienceUnavailable);
        }

        if (lookup.Audience is null)
        {
            return Result.Success<CatalogStorefrontContext?>(null);
        }

        CustomerStorefrontAudience audience = lookup.Audience;
        return new CatalogStorefrontContext(
            audience.CustomerId,
            audience.StoreId,
            audience.CustomerCategoryIds,
            audience.StoreCategoryIds);
    }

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

    public static async Task<bool> AllowsProductAsync(
        DbConnection connection,
        Guid productId,
        CatalogStorefrontContext? context,
        CancellationToken cancellationToken = default)
    {
        Guid[] allowed = await FilterAllowedIdsAsync(connection, [productId], context, cancellationToken);
        return allowed.Length == 1;
    }

    public static async Task<Guid[]> FilterAllowedIdsAsync(
        DbConnection connection,
        IReadOnlyList<Guid> productIds,
        CatalogStorefrontContext? context,
        CancellationToken cancellationToken = default)
    {
        if (productIds.Count == 0 || context is null)
        {
            return [.. productIds];
        }

        const string sql =
            """
            SELECT ProductId, Kind, AudienceId
            FROM [catalog].ProductAudienceRestrictions
            WHERE ProductId IN @ProductIds
            """;
        List<AudienceProductRow> rows =
            (await connection.QueryAsync<AudienceProductRow>(new CommandDefinition(sql, new { ProductIds = productIds }, cancellationToken: cancellationToken))).AsList();
        var byProduct = rows
            .GroupBy(row => row.ProductId)
            .ToDictionary(group => group.Key, group => group.ToArray());
        var customerCategories = context.CustomerCategoryIds.ToHashSet();
        var storeCategories = context.StoreCategoryIds.ToHashSet();

        var allowed = new List<Guid>(productIds.Count);
        foreach (Guid productId in productIds)
        {
            AudienceProductRow[] restrictions = byProduct.GetValueOrDefault(productId) ?? [];
            if (Matches(restrictions, customerCategories, storeCategories))
            {
                allowed.Add(productId);
            }
        }

        return [.. allowed];
    }

    private static bool Matches(
        IReadOnlyList<AudienceProductRow> rows,
        HashSet<Guid> customerCategories,
        HashSet<Guid> storeCategories)
    {
        var customerTargets = rows
            .Where(row => string.Equals(row.Kind, nameof(CatalogAudienceKind.CustomerCategory), StringComparison.OrdinalIgnoreCase))
            .Select(row => row.AudienceId)
            .ToHashSet();
        var storeTargets = rows
            .Where(row => string.Equals(row.Kind, nameof(CatalogAudienceKind.StoreCategory), StringComparison.OrdinalIgnoreCase))
            .Select(row => row.AudienceId)
            .ToHashSet();

        return CatalogPresentationPolicy.AudienceMatches(
            customerTargets,
            storeTargets,
            customerCategories,
            storeCategories);
    }

    private sealed record AudienceProductRow(Guid ProductId, string Kind, Guid AudienceId);
}
