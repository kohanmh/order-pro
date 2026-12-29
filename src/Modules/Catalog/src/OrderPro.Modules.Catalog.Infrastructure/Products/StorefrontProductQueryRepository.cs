using OrderPro.Modules.Catalog.Application.Products.Queries.GetPromotionCategoryProductIds;
using Dapper;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using static OrderPro.Modules.Catalog.Application.Products.Queries.GetRelatedProductIds.GetRelatedProductIdsQueryHandler;
using static OrderPro.Modules.Catalog.Application.Products.Queries.FilterStorefrontCandidateIds.FilterStorefrontCandidateIdsQueryHandler;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal sealed class StorefrontProductQueryRepository(IDapperQueryExecutor<CatalogQueryModule> executor) : IStorefrontProductQueryRepository
{
    public Task<(ProductBrandRow? Product, IReadOnlyList<CategoryLink> Links, IReadOnlyList<CategoryNode> Categories)>
        GetRelatedProductSourceAsync(Guid productId, CancellationToken cancellationToken)
    {
        const string productSql =
            """
            SELECT p.BrandId
            FROM [catalog].Products AS p
            WHERE p.Id = @ProductId AND p.IsActive = 1;

            SELECT pc.CategoryId, c.ParentId
            FROM [catalog].ProductCategories AS pc
            INNER JOIN [catalog].Categories AS c ON c.Id = pc.CategoryId
            WHERE pc.ProductId = @ProductId AND c.IsActive = 1;

            SELECT c.Id, c.ParentId
            FROM [catalog].Categories AS c
            WHERE c.IsActive = 1;
            """;

        return executor.QueryDetailAsync<ProductBrandRow, CategoryLink, CategoryNode>(
            QueryConsistency.Eventual, "catalog.GetRelatedProductSource", productSql,
            new { ProductId = productId }, cancellationToken);
    }

    public async Task<CandidateRow[]> GetRelatedProductCandidatesAsync(
        Guid productId, Guid[] referenceCategoryIds, CatalogStorefrontContext scope, CancellationToken cancellationToken)
    {
        const string candidateSql =
            """
            SELECT DISTINCT p.Id, p.BrandId, p.MinOrderQuantity, p.MaxOrderQuantity, p.PackSize
            FROM [catalog].Products AS p
            INNER JOIN [catalog].ProductCategories AS pc ON pc.ProductId = p.Id
            WHERE p.IsActive = 1
                AND p.Id <> @ProductId
                AND pc.CategoryId IN @CategoryIds
            """ + "\n" + StorefrontScopeSql.AudienceSql;
        var candidateParameters = new DynamicParameters(new
        {
            ProductId = productId,
            CategoryIds = referenceCategoryIds
        });
        candidateParameters.AddDynamicParams(StorefrontScopeSql.AudienceParameters(scope));

        return (await executor.QueryAsync<CandidateRow>(
            QueryConsistency.Eventual, "catalog.GetRelatedProductCandidates", candidateSql,
            candidateParameters, cancellationToken)).ToArray();
    }

    public async Task<Guid[]> GetPromotionStoreProductIdsAsync(CatalogStorefrontContext scope, CancellationToken cancellationToken)
    {
        const string sql =
            "SELECT p.Id FROM [catalog].Products AS p WHERE p.IsActive = 1 AND "
            + StorefrontScopeSql.HasActiveCategorySql + " " + StorefrontScopeSql.AudienceSql;

        return (await executor.QueryAsync<Guid>(
            QueryConsistency.Eventual, "catalog.GetPromotionStoreProductIds", sql,
            StorefrontScopeSql.AudienceParameters(scope), cancellationToken)).ToArray();
    }

    public Task<IReadOnlyList<StorefrontCandidateRow>> GetStorefrontCandidatesAsync(Guid[] requested, CancellationToken cancellationToken)
    {
        const string productSql =
            """
            SELECT
                p.[Id] AS Id,
                p.[Name] AS Name,
                p.[BasePrice] AS BasePrice,
                p.[MinOrderQuantity] AS MinOrderQuantity,
                p.[MaxOrderQuantity] AS MaxOrderQuantity,
                p.[PackSize] AS PackSize,
                p.[BrandId] AS BrandId,
                p.[VendorID] AS VendorId
            FROM [catalog].[Products] AS p
            WHERE p.[IsActive] = 1
              AND p.[Id] IN @Ids;
            """;

        return executor.QueryAsync<StorefrontCandidateRow>(
            QueryConsistency.Eventual, "catalog.GetStorefrontCandidates", productSql, new { Ids = requested }, cancellationToken);
    }

    public async Task<HashSet<Guid>> GetMatchingStorefrontCategoriesAsync(Guid[] requested, Guid[] categoryIds, CancellationToken cancellationToken)
    {
        const string categorySql =
            """
            SELECT DISTINCT pc.[ProductId]
            FROM [catalog].[ProductCategories] AS pc
            WHERE pc.[ProductId] IN @Ids
              AND pc.[CategoryId] IN @CategoryIds;
            """;

        return (await executor.QueryAsync<Guid>(
            QueryConsistency.Eventual, "catalog.GetMatchingStorefrontCategories", categorySql, new { Ids = requested, CategoryIds = categoryIds }, cancellationToken)).ToHashSet();
    }

    public async Task<HashSet<Guid>> GetActiveStorefrontBrandsAsync(Guid[] brandIds, CancellationToken cancellationToken)
    {
        const string brandSql =
            """
            SELECT b.[Id]
            FROM [catalog].[Brands] AS b
            WHERE b.[IsActive] = 1
              AND b.[Id] IN @BrandIds;
            """;

        return (await executor.QueryAsync<Guid>(
            QueryConsistency.Eventual, "catalog.GetActiveStorefrontBrands", brandSql, new { BrandIds = brandIds }, cancellationToken)).ToHashSet();
    }

    public async Task<List<Guid>> LoadPromotionCandidatesAsync(Guid[] categories, Guid[] productIds,
        CatalogStorefrontContext scope, CancellationToken cancellationToken)
    {
        const string categorySql =
            """
            SELECT DISTINCT p.Id
            FROM [catalog].Products AS p
            INNER JOIN [catalog].ProductCategories AS pc ON pc.ProductId = p.Id
            INNER JOIN [catalog].Categories AS c ON c.Id = pc.CategoryId AND c.IsActive = 1
            WHERE p.IsActive = 1 AND pc.CategoryId IN @CategoryIds
            """ + " " + StorefrontScopeSql.AudienceSql;
        const string productSql =
            """
            SELECT p.Id
            FROM [catalog].Products AS p
            WHERE p.IsActive = 1 AND p.Id IN @ProductIds
            """ + " AND " + StorefrontScopeSql.HasActiveCategorySql + " " + StorefrontScopeSql.AudienceSql;
        DynamicParameters parameters = new(StorefrontScopeSql.AudienceParameters(scope));
        List<Guid> ids = [];
        if (categories.Length > 0)
        {
            parameters.Add("CategoryIds", categories);
            ids.AddRange(await executor.QueryAsync<Guid>(QueryConsistency.Eventual, "catalog.Promotion.categorySql",
                categorySql, parameters, cancellationToken));
        }
        foreach (Guid[] batch in productIds.Chunk(500))
        {
            parameters.Add("ProductIds", batch);
            ids.AddRange(await executor.QueryAsync<Guid>(QueryConsistency.Eventual, "catalog.Promotion.productSql",
                productSql, parameters, cancellationToken));
        }
        return ids;
    }

    public Task<IReadOnlyList<GetPromotionCategoryProductIdsQueryHandler.CategoryLink>> LoadPromotionCategoryLinksAsync(
        Guid[] ids, CancellationToken cancellationToken)
    {
        const string linksSql =
            """
            SELECT ProductId, CategoryId
            FROM [catalog].ProductCategories
            WHERE ProductId IN @Ids
            """;
        return executor.QueryAsync<GetPromotionCategoryProductIdsQueryHandler.CategoryLink>(
            QueryConsistency.Eventual, "catalog.Promotion.CategoryLinks", linksSql, new { Ids = ids }, cancellationToken);
    }
}
