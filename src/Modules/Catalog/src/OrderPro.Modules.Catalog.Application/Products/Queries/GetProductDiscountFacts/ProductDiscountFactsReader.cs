using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts;

internal static class ProductDiscountFactsReader
{
    internal static async Task<Result<IReadOnlyList<ProductDiscountFactsResponse>>> ReadManyAsync(
        IDbConnectionFactory dbConnectionFactory,
        IUserProductAccess productAccess,
        IReadOnlyList<Guid> productIds,
        Guid userId,
        CancellationToken cancellationToken)
    {
        Guid[] ids = productIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length is 0 or > 100)
        {
            return Result.Failure<IReadOnlyList<ProductDiscountFactsResponse>>(ProductErrors.InvalidProductIds);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string productSql =
            """
            SELECT
                p.[Id],
                p.[Name],
                p.[Sku],
                p.[Unit],
                p.[MinOrderQuantity],
                p.[MaxOrderQuantity],
                p.[PackSize],
                p.[PiecesPerCarton],
                p.[TaxRateId],
                p.[VendorID]
            FROM [catalog].Products AS p
            WHERE p.Id IN @Ids AND p.IsActive = 1;
            """;
        List<ProductFactsRow> products = (await connection.QueryAsync<ProductFactsRow>(
            new CommandDefinition(productSql, new { Ids = ids }, cancellationToken: cancellationToken))).AsList();
        var byId = products.ToDictionary(product => product.Id);

        const string categoryLinkSql =
            """
            SELECT [ProductId], [CategoryId]
            FROM [catalog].ProductCategories
            WHERE [ProductId] IN @Ids
            ORDER BY [ProductId], [CategoryId];
            """;
        List<CategoryLinkRow> links = (await connection.QueryAsync<CategoryLinkRow>(
            new CommandDefinition(categoryLinkSql, new { Ids = ids }, cancellationToken: cancellationToken))).AsList();
        ILookup<Guid, Guid> categoriesByProduct = links.ToLookup(link => link.ProductId, link => link.CategoryId);

        Result<HashSet<Guid>?> allowed = await UserCategoryScope.ExpandAsync(
            productAccess,
            connection,
            userId,
            cancellationToken);
        if (allowed.IsFailure)
        {
            return Result.Failure<IReadOnlyList<ProductDiscountFactsResponse>>(allowed.Error);
        }

        const string categorySql =
            """
            SELECT [Id], [Name], [ParentId], [TaxRateId], [IsActive]
            FROM [catalog].Categories
            """;
        var categoryMap = (await connection.QueryAsync<TaxCategoryNode>(
            new CommandDefinition(categorySql, cancellationToken: cancellationToken))).ToDictionary(node => node.Id);

        const string taxSql =
            """
            SELECT [Id], [Name], [Percent], [IsDefault], [IsActive], [CreatedAtUtc]
            FROM [catalog].TaxRates
            WHERE [IsActive] = 1
            """;
        var taxMap = (await connection.QueryAsync<TaxRateCandidate>(
            new CommandDefinition(taxSql, cancellationToken: cancellationToken))).ToDictionary(rate => rate.Id);

        Guid[] allCategoryIds = links.Select(link => link.CategoryId).Distinct().ToArray();
        List<MethodRow> restrictions = [];
        if (allCategoryIds.Length > 0)
        {
            const string restrictionSql =
                """
                SELECT [CategoryId], [Kind], [MethodId]
                FROM [catalog].CategoryMethodRestrictions
                WHERE [CategoryId] IN @Ids
                """;
            restrictions = (await connection.QueryAsync<MethodRow>(
                new CommandDefinition(restrictionSql, new { Ids = allCategoryIds }, cancellationToken: cancellationToken))).AsList();
        }

        var responses = new List<ProductDiscountFactsResponse>(ids.Length);
        foreach (Guid id in ids)
        {
            if (!byId.TryGetValue(id, out ProductFactsRow? product))
            {
                return Result.Failure<IReadOnlyList<ProductDiscountFactsResponse>>(ProductErrors.NotFound(id));
            }

            Guid[] categoryIds = categoriesByProduct[id].ToArray();
            if (!UserCategoryScope.Allows(allowed.Value, categoryIds))
            {
                return Result.Failure<IReadOnlyList<ProductDiscountFactsResponse>>(ProductErrors.CategoryNotPermitted);
            }

            decimal taxPercent = TaxPolicy.Resolve(product.TaxRateId, categoryIds, categoryMap, taxMap)?.Rate.Percent ?? 0m;
            responses.Add(new ProductDiscountFactsResponse(
                product.Id,
                product.Name,
                product.Sku,
                product.Unit,
                product.MinOrderQuantity,
                product.MaxOrderQuantity,
                product.PackSize,
                product.PiecesPerCarton,
                taxPercent,
                categoryIds,
                Intersect(categoryIds, restrictions, "Payment"),
                Intersect(categoryIds, restrictions, "Delivery"),
                product.VendorId ?? Guid.Empty));
        }

        return responses;
    }

    /// <summary>
    /// Lightweight bulk scope check: returns the subset of <paramref name="productIds"/>
    /// (input order preserved) that exists, is active, and is permitted for the user
    /// under the same <see cref="UserCategoryScope"/> policy as the full facts read.
    /// Unlike <see cref="ReadManyAsync"/> it never fails the whole batch for one
    /// ineligible product; identity/scope failures still fail closed.
    /// </summary>
    internal static async Task<Result<IReadOnlyList<Guid>>> ReadPermittedIdsAsync(
        IDbConnectionFactory dbConnectionFactory,
        IUserProductAccess productAccess,
        IReadOnlyList<Guid> productIds,
        Guid userId,
        CancellationToken cancellationToken)
    {
        Guid[] ids = productIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string productSql =
            """
            SELECT p.[Id]
            FROM [catalog].Products AS p
            WHERE p.Id IN @Ids AND p.IsActive = 1
            """ + " AND " + CatalogStorefrontScope.HasActiveCategorySql + ";";
        List<Guid> activeIds = (await connection.QueryAsync<Guid>(
            new CommandDefinition(productSql, new { Ids = ids }, cancellationToken: cancellationToken))).AsList();
        var active = activeIds.ToHashSet();

        const string categoryLinkSql =
            """
            SELECT [ProductId], [CategoryId]
            FROM [catalog].ProductCategories
            WHERE [ProductId] IN @Ids
            ORDER BY [ProductId], [CategoryId];
            """;
        List<CategoryLinkRow> links = (await connection.QueryAsync<CategoryLinkRow>(
            new CommandDefinition(categoryLinkSql, new { Ids = ids }, cancellationToken: cancellationToken))).AsList();
        ILookup<Guid, Guid> categoriesByProduct = links.ToLookup(link => link.ProductId, link => link.CategoryId);

        Result<HashSet<Guid>?> allowed = await UserCategoryScope.ExpandAsync(
            productAccess,
            connection,
            userId,
            cancellationToken);
        if (allowed.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(allowed.Error);
        }

        return Result.Success<IReadOnlyList<Guid>>(
        [
            .. ids.Where(id => active.Contains(id)
                && UserCategoryScope.Allows(allowed.Value, categoriesByProduct[id].ToArray()))
        ]);
    }

    private static Guid[]? Intersect(
        IReadOnlyList<Guid> categories,
        IReadOnlyList<MethodRow> rows,
        string kind)
    {
        HashSet<Guid>? allowed = null;
        foreach (Guid category in categories)
        {
            var values = rows
                .Where(row => row.CategoryId == category && row.Kind == kind)
                .Select(row => row.MethodId)
                .ToHashSet();
            if (values.Count == 0)
            {
                continue;
            }

            allowed = allowed is null ? values : new HashSet<Guid>(allowed.Intersect(values));
        }

        return allowed?.Order().ToArray();
    }

    private sealed record ProductFactsRow(
        Guid Id,
        string Name,
        string Sku,
        string Unit,
        int MinOrderQuantity,
        int MaxOrderQuantity,
        int PackSize,
        int PiecesPerCarton,
        Guid? TaxRateId,
        Guid? VendorId);

    private sealed record CategoryLinkRow(Guid ProductId, Guid CategoryId);

    private sealed record MethodRow(Guid CategoryId, string Kind, Guid MethodId);
}
