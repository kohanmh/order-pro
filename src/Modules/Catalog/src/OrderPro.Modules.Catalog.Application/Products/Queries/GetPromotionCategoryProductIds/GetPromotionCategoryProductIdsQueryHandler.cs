using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetPromotionCategoryProductIds;

internal sealed class GetPromotionCategoryProductIdsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerStoreAccessApi customerApi,
    IUserProductAccess productAccess)
    : IQueryHandler<GetPromotionCategoryProductIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetPromotionCategoryProductIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] categories = [.. request.CategoryIds.Where(id => id != Guid.Empty).Distinct()];
        Guid[] productIds = [.. (request.ProductIds ?? []).Where(id => id != Guid.Empty).Distinct()];
        if (categories.Length == 0 && productIds.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Result<CatalogStorefrontContext?> scope = await CatalogStorefrontScope.ResolveAsync(
            customerApi, request.UserId, request.CustomerId, request.StoreId, cancellationToken);
        if (scope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(scope.Error);
        }
        if (scope.Value is null)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        Result<HashSet<Guid>?> allowedCategories = await UserCategoryScope.ExpandAsync(
            productAccess, connection, request.UserId, cancellationToken);
        if (allowedCategories.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(allowedCategories.Error);
        }

        const string categorySql =
            """
            SELECT DISTINCT p.Id
            FROM [catalog].Products AS p
            INNER JOIN [catalog].ProductCategories AS pc ON pc.ProductId = p.Id
            INNER JOIN [catalog].Categories AS c ON c.Id = pc.CategoryId AND c.IsActive = 1
            WHERE p.IsActive = 1 AND pc.CategoryId IN @CategoryIds 
            """ + CatalogStorefrontScope.AudienceSql;
        const string productSql =
            """
            SELECT p.Id
            FROM [catalog].Products AS p
            WHERE p.IsActive = 1 AND p.Id IN @ProductIds
            """ + " AND " + CatalogStorefrontScope.HasActiveCategorySql + " " + CatalogStorefrontScope.AudienceSql;
        DynamicParameters parameters = new(CatalogStorefrontScope.AudienceParameters(scope.Value));
        List<Guid> ids = [];
        if (categories.Length > 0)
        {
            parameters.Add("CategoryIds", categories);
            ids.AddRange(await connection.QueryAsync<Guid>(
                new CommandDefinition(categorySql, parameters, cancellationToken: cancellationToken)));
        }
        foreach (Guid[] batch in productIds.Chunk(500))
        {
            parameters.Add("ProductIds", batch);
            ids.AddRange(await connection.QueryAsync<Guid>(
                new CommandDefinition(productSql, parameters, cancellationToken: cancellationToken)));
        }
        ids = [.. ids.Distinct()];

        if (allowedCategories.Value is null)
        {
            return ids;
        }
        if (allowedCategories.Value.Count == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        const string linksSql =
            """
            SELECT ProductId, CategoryId
            FROM [catalog].ProductCategories
            WHERE ProductId IN @Ids
            """;
        var permitted = new List<Guid>();
        foreach (Guid[] batch in ids.Chunk(500))
        {
            IEnumerable<CategoryLink> links = await connection.QueryAsync<CategoryLink>(
                new CommandDefinition(linksSql, new { Ids = batch }, cancellationToken: cancellationToken));
            ILookup<Guid, Guid> byProduct = links.ToLookup(link => link.ProductId, link => link.CategoryId);
            permitted.AddRange(batch.Where(id => UserCategoryScope.Allows(
                allowedCategories.Value, byProduct[id])));
        }
        return permitted;
    }

    private sealed record CategoryLink(Guid ProductId, Guid CategoryId);
}
