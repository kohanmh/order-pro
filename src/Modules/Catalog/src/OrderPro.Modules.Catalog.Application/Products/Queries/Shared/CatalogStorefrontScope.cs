using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Customers;
using OrderPro.Modules.Catalog.Domain.Homepage;
using OrderPro.Modules.Catalog.Domain.Products;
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
        IAudienceCategoryLookupClient audienceLookup,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        if (storeId == Guid.Empty)
        {
            return Result.Success<CatalogStorefrontContext?>(null);
        }

        // Store without customer is not a valid storefront scope (avoids ambiguous null → 404/500).
        if (customerId == Guid.Empty)
        {
            return Result.Failure<CatalogStorefrontContext?>(ProductErrors.StoreUnavailable);
        }

        Task<Result<bool>> storeAllowedTask = audienceLookup.IsActiveStoreForCustomerAsync(
            customerId,
            storeId,
            cancellationToken);
        Task<Result<IReadOnlyList<Guid>>> customerCategoriesTask =
            audienceLookup.GetAssignedCustomerCategoryIdsAsync(customerId, cancellationToken);
        Task<Result<IReadOnlyList<Guid>>> storeCategoriesTask =
            audienceLookup.GetAssignedStoreCategoryIdsAsync(storeId, cancellationToken);

        await Task.WhenAll(storeAllowedTask, customerCategoriesTask, storeCategoriesTask);

        Result<bool> storeAllowed = await storeAllowedTask;
        if (storeAllowed.IsFailure)
        {
            return Result.Failure<CatalogStorefrontContext?>(storeAllowed.Error);
        }

        if (!storeAllowed.Value)
        {
            return Result.Success<CatalogStorefrontContext?>(null);
        }

        Result<IReadOnlyList<Guid>> customerCategories = await customerCategoriesTask;
        if (customerCategories.IsFailure)
        {
            return Result.Failure<CatalogStorefrontContext?>(HomepageSectionErrors.AudienceUnavailable);
        }

        Result<IReadOnlyList<Guid>> storeCategories = await storeCategoriesTask;
        if (storeCategories.IsFailure)
        {
            return Result.Failure<CatalogStorefrontContext?>(HomepageSectionErrors.AudienceUnavailable);
        }

        return new CatalogStorefrontContext(
            customerId,
            storeId,
            customerCategories.Value,
            storeCategories.Value);
    }

    public static async Task<Result<CatalogStorefrontContext?>> ResolveAsync(
        ICustomerApi customerApi,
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

        Task<bool> storeAllowedTask = customerApi.IsStoreAccessibleAsync(
            userId,
            customerId,
            storeId,
            cancellationToken);
        Task<IReadOnlyList<Guid>> customerCategoriesTask =
            customerApi.GetAssignedCustomerCategoryIdsAsync(customerId, cancellationToken);
        Task<IReadOnlyList<Guid>> storeCategoriesTask =
            customerApi.GetAssignedStoreCategoryIdsAsync(storeId, cancellationToken);

        await Task.WhenAll(storeAllowedTask, customerCategoriesTask, storeCategoriesTask);

        if (!await storeAllowedTask)
        {
            return Result.Success<CatalogStorefrontContext?>(null);
        }

        return new CatalogStorefrontContext(
            customerId,
            storeId,
            await customerCategoriesTask,
            await storeCategoriesTask);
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
        CatalogStorefrontContext? context)
    {
        Guid[] allowed = await FilterAllowedIdsAsync(connection, [productId], context);
        return allowed.Length == 1;
    }

    public static async Task<Guid[]> FilterAllowedIdsAsync(
        DbConnection connection,
        IReadOnlyList<Guid> productIds,
        CatalogStorefrontContext? context)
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
            (await connection.QueryAsync<AudienceProductRow>(sql, new { ProductIds = productIds })).AsList();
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
