using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProducts;

internal sealed class GetActiveBranchProductsQueryHandler(IDbConnectionFactory dbConnectionFactory)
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT DISTINCT
                v.[Id] AS VendorId,
                vp.[VendorBranchId],
                vp.[ProductId]
            FROM [pricing].[VendorProducts] AS vp
            INNER JOIN [pricing].[VendorBranches] AS vb ON vb.Id = vp.VendorBranchId
            INNER JOIN [pricing].[Vendors] AS v ON v.Id = vb.VendorId
            WHERE vp.[VendorBranchId] IN @VendorBranchIds
              AND vp.[IsActive] = 1
              AND vb.[IsActive] = 1
              AND v.[IsActive] = 1;
            """;

        List<ActiveBranchProductResponse> products = (await connection.QueryAsync<ActiveBranchProductResponse>(
            new CommandDefinition(
                sql,
                new { VendorBranchIds = branchIds },
                cancellationToken: cancellationToken))).AsList();

        return products;
    }
}
