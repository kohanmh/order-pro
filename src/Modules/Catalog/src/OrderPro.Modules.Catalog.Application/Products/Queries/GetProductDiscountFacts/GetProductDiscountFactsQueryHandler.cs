using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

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
            (await connection.QueryAsync<Guid>(new CommandDefinition(categoryLinkSql, new { product.Id }, cancellationToken: cancellationToken))).AsList().ToArray();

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
            SELECT [Id], [Name], [ParentId], [TaxRateId], [IsActive]
            FROM [catalog].Categories
            """;
        var categoryMap = (await connection.QueryAsync<TaxCategoryNode>(categorySql)).ToDictionary(x => x.Id);

        const string taxSql =
            """
            SELECT [Id], [Name], [Percent], [IsDefault], [IsActive], [CreatedAtUtc]
            FROM [catalog].TaxRates
            WHERE [IsActive] = 1
            """;
        var taxMap = (await connection.QueryAsync<TaxRateCandidate>(taxSql)).ToDictionary(x => x.Id);

        decimal taxPercent = TaxPolicy.Resolve(product.TaxRateId, categoryIds, categoryMap, taxMap)?.Rate.Percent ?? 0m;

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

    private sealed record MethodRow(Guid CategoryId, string Kind, Guid MethodId);
}
