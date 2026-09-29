using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts;

internal sealed class GetProductDiscountFactsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserProductAccess productAccess)
    : IQueryHandler<GetProductDiscountFactsQuery, ProductDiscountFactsResponse>
{
    public async Task<Result<ProductDiscountFactsResponse>> Handle(
        GetProductDiscountFactsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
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
                p.[TaxRateId]
            FROM [catalog].Products AS p
            WHERE p.Id = @Id AND p.IsActive = 1;
            """;

        ProductFactsRow? product = await connection.QuerySingleOrDefaultAsync<ProductFactsRow>(
            productSql,
            new { Id = request.ProductId });
        if (product is null)
        {
            return Result.Failure<ProductDiscountFactsResponse>(ProductErrors.NotFound(request.ProductId));
        }

        const string categoryLinkSql =
            """
            SELECT [CategoryId]
            FROM [catalog].ProductCategories
            WHERE [ProductId] = @Id
            ORDER BY [CategoryId];
            """;
        Guid[] categoryIds =
            (await connection.QueryAsync<Guid>(categoryLinkSql, new { product.Id })).AsList().ToArray();

        Result<HashSet<Guid>?> allowed = await UserCategoryScope.ExpandAsync(
            productAccess,
            connection,
            request.UserId,
            cancellationToken);
        if (allowed.IsFailure)
        {
            return Result.Failure<ProductDiscountFactsResponse>(allowed.Error);
        }

        if (!UserCategoryScope.Allows(allowed.Value, categoryIds))
        {
            return Result.Failure<ProductDiscountFactsResponse>(ProductErrors.CategoryNotPermitted);
        }

        const string categorySql =
            """
            SELECT [Id], [ParentId], [TaxRateId], [IsActive]
            FROM [catalog].Categories
            """;
        List<CategoryTaxRow> categories = (await connection.QueryAsync<CategoryTaxRow>(categorySql)).AsList();
        var categoryMap = categories.ToDictionary(x => x.Id);

        const string taxSql =
            """
            SELECT [Id], [Percent], [IsDefault], [CreatedAtUtc]
            FROM [catalog].TaxRates
            WHERE [IsActive] = 1
            """;
        List<TaxCardRow> taxes = (await connection.QueryAsync<TaxCardRow>(taxSql)).AsList();
        var taxMap = taxes.ToDictionary(x => x.Id);

        var assigned = categoryIds
            .Where(id => categoryMap.TryGetValue(id, out CategoryTaxRow? category) && category.IsActive)
            .Select(id => categoryMap[id])
            .ToList();

        decimal taxPercent = ResolveTax(product, assigned, categoryMap, taxMap);

        List<MethodRow> restrictions = [];
        if (categoryIds.Length > 0)
        {
            const string restrictionSql =
                """
                SELECT [CategoryId], [Kind], [MethodId]
                FROM [catalog].CategoryMethodRestrictions
                WHERE [CategoryId] IN @Ids
                """;
            restrictions = (await connection.QueryAsync<MethodRow>(restrictionSql, new { Ids = categoryIds })).AsList();
        }

        return new ProductDiscountFactsResponse(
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
            Intersect(categoryIds, restrictions, "Delivery"));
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
                .Where(x => x.CategoryId == category && x.Kind == kind)
                .Select(x => x.MethodId)
                .ToHashSet();
            if (values.Count == 0)
            {
                continue;
            }

            allowed = allowed is null ? values : new HashSet<Guid>(allowed.Intersect(values));
        }

        return allowed?.Order().ToArray();
    }

    private static decimal ResolveTax(
        ProductFactsRow product,
        IReadOnlyList<CategoryTaxRow> assigned,
        IReadOnlyDictionary<Guid, CategoryTaxRow> allCategories,
        IReadOnlyDictionary<Guid, TaxCardRow> activeTaxRates)
    {
        if (product.TaxRateId.HasValue && activeTaxRates.TryGetValue(product.TaxRateId.Value, out TaxCardRow? productRate))
        {
            return productRate.Percent;
        }

        var categoryRates = new Dictionary<Guid, (int Depth, decimal Percent)>();
        foreach (CategoryTaxRow assignedCategory in assigned)
        {
            CategoryTaxRow? current = assignedCategory;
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

    private static int HierarchyDepth(
        CategoryTaxRow category,
        IReadOnlyDictionary<Guid, CategoryTaxRow> allCategories)
    {
        int depth = 0;
        CategoryTaxRow current = category;
        var visited = new HashSet<Guid> { current.Id };
        while (current.ParentId.HasValue
            && allCategories.TryGetValue(current.ParentId.Value, out CategoryTaxRow? parent)
            && visited.Add(parent.Id))
        {
            depth++;
            current = parent;
        }

        return depth;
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
        Guid? TaxRateId);

    private sealed record CategoryTaxRow(Guid Id, Guid? ParentId, Guid? TaxRateId, bool IsActive);

    private sealed record MethodRow(Guid CategoryId, string Kind, Guid MethodId);
}
