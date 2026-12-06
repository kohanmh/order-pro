using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetRelatedProductIds;

internal sealed class GetRelatedProductIdsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customerApi,
    IStorefrontProductPricing storefrontPricing)
    : IQueryHandler<GetRelatedProductIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetRelatedProductIdsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ProductId == Guid.Empty || request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<Guid>>(ProductErrors.ContextRequired);
        }

        Result<CatalogStorefrontContext?> storefront = await CatalogStorefrontScope.ResolveAsync(
            customerApi, request.UserId, request.CustomerId, request.StoreId, cancellationToken);
        if (storefront.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(storefront.Error);
        }
        if (storefront.Value is null)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        int limit = Math.Clamp(request.Limit, 1, 10);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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
        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(
            new CommandDefinition(productSql, new { request.ProductId }, cancellationToken: cancellationToken));
        ProductBrandRow? product = await grid.ReadSingleOrDefaultAsync<ProductBrandRow>();
        if (product is null)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        CategoryLink[] productCategories = (await grid.ReadAsync<CategoryLink>()).ToArray();
        CategoryNode[] categories = (await grid.ReadAsync<CategoryNode>()).ToArray();
        Guid[] referenceCategoryIds = LowestCategoryIds(productCategories, categories);
        if (referenceCategoryIds.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        const string candidateSql =
            """
            SELECT DISTINCT p.Id, p.BrandId
            FROM [catalog].Products AS p
            INNER JOIN [catalog].ProductCategories AS pc ON pc.ProductId = p.Id
            WHERE p.IsActive = 1
                AND p.Id <> @ProductId
                AND pc.CategoryId IN @CategoryIds
            """ + "\n" + CatalogStorefrontScope.AudienceSql;
        var candidateParameters = new DynamicParameters(new
        {
            request.ProductId,
            CategoryIds = referenceCategoryIds
        });
        candidateParameters.AddDynamicParams(CatalogStorefrontScope.AudienceParameters(storefront.Value));
        CandidateRow[] candidates = (await connection.QueryAsync<CandidateRow>(new CommandDefinition(
            candidateSql,
            candidateParameters,
            cancellationToken: cancellationToken))).ToArray();
        if (candidates.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Guid[] eligible = await storefrontPricing.EligibleProductIdsAsync(
            request.StoreId, null, null, candidates.Select(item => item.Id).ToArray(), null, cancellationToken);
        HashSet<Guid> eligibleSet = eligible.ToHashSet();
        return candidates
            .Where(item => eligibleSet.Contains(item.Id))
            .OrderBy(item => item.BrandId == product.BrandId ? 0 : 1)
            .ThenBy(item => item.Id)
            .Take(limit)
            .Select(item => item.Id)
            .ToArray();
    }

    private static Guid[] LowestCategoryIds(
        IReadOnlyList<CategoryLink> productCategories,
        IReadOnlyList<CategoryNode> categories)
    {
        var parents = categories.ToDictionary(item => item.Id, item => item.ParentId);
        var depths = new Dictionary<Guid, int>();
        int Depth(Guid id)
        {
            if (depths.TryGetValue(id, out int value))
            {
                return value;
            }
            int depth = 0;
            HashSet<Guid> seen = [];
            Guid? current = id;
            while (current is Guid categoryId && parents.TryGetValue(categoryId, out Guid? parent))
            {
                if (!seen.Add(categoryId))
                {
                    break;
                }
                depth++;
                current = parent;
            }
            depths[id] = depth;
            return depth;
        }

        int maxDepth = productCategories.Max(item => Depth(item.CategoryId));
        return productCategories
            .Where(item => Depth(item.CategoryId) == maxDepth)
            .Select(item => item.CategoryId)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();
    }

    private sealed record ProductBrandRow(Guid BrandId);
    private sealed record CategoryLink(Guid CategoryId, Guid? ParentId);
    private sealed record CategoryNode(Guid Id, Guid? ParentId);
    private sealed record CandidateRow(Guid Id, Guid BrandId);
}
