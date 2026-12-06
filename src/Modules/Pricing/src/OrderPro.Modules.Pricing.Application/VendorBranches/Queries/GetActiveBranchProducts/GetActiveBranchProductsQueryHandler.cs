using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProducts;

internal sealed class GetActiveBranchProductsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogApi catalogApi)
    : IQueryHandler<GetActiveBranchProductsQuery, IReadOnlyList<ActiveBranchProductResponse>>
{
    public async Task<Result<IReadOnlyList<ActiveBranchProductResponse>>> Handle(
        GetActiveBranchProductsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] branchIds =
        [
            .. (request.VendorBranchIds ?? [])
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
        if (branchIds.Length == 0)
        {
            return Array.Empty<ActiveBranchProductResponse>();
        }

        Guid[]? productIds = request.ProductIds is null
            ? null
            :
            [
                .. request.ProductIds
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        if (request.ProductIds is not null && productIds!.Length == 0)
        {
            return Array.Empty<ActiveBranchProductResponse>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT DISTINCT
                v.[Id] AS VendorId,
                vp.[VendorBranchId],
                vp.[ProductId],
                vp.[Id] AS VendorProductId,
                NULLIF(vp.[MinimumQuantity], 0) AS MinimumQuantity
            FROM [pricing].[VendorProducts] AS vp
            INNER JOIN [pricing].[VendorBranches] AS vb ON vb.Id = vp.VendorBranchId
            INNER JOIN [pricing].[Vendors] AS v ON v.Id = vb.VendorId
            WHERE vp.[VendorBranchId] IN @VendorBranchIds
              AND (@VendorProductId IS NULL OR vp.[Id] = @VendorProductId)
              AND (@FilterProducts = 0 OR vp.[ProductId] IN @ProductIds)
              AND vp.[IsActive] = 1
              AND vb.[IsActive] = 1
              AND v.[IsActive] = 1;
            """;

        List<ActiveBranchProductResponse> products = (await connection.QueryAsync<ActiveBranchProductResponse>(
            new CommandDefinition(
                sql,
                new
                {
                    VendorBranchIds = branchIds,
                    request.VendorProductId,
                    FilterProducts = productIds is null ? 0 : 1,
                    ProductIds = productIds ?? [Guid.Empty]
                },
                cancellationToken: cancellationToken))).AsList();

        if (products.Count == 0)
        {
            return products;
        }

        // Catalog.Product.VendorId owns the product: offers under another
        // vendor (or without a valid owner) are not orderable/display-eligible.
        Guid[] distinctProductIds = [.. products.Select(product => product.ProductId).Distinct()];
        var lookups = new List<CatalogProductLookupItem>(distinctProductIds.Length);
        foreach (Guid[] batch in distinctProductIds.Chunk(500))
        {
            IReadOnlyList<CatalogProductLookupItem> batchLookups =
                await catalogApi.LookupProductsAsync(batch, cancellationToken);
            lookups.AddRange(batchLookups);
        }
        var ownerByProduct = lookups
            .Where(item => item.Id != Guid.Empty && item.IsActive)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().VendorId);

        List<ActiveBranchProductResponse> eligible =
        [
            .. products.Where(product =>
                ownerByProduct.GetValueOrDefault(product.ProductId) is Guid ownerId
                && ownerId != Guid.Empty
                && ownerId == product.VendorId)
        ];
        return eligible;
    }
}
