using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProducts;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetActiveVendorOffers;

internal sealed class GetActiveVendorOffersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetActiveVendorOffersQuery, IReadOnlyList<ActiveBranchProductResponse>>
{
    public async Task<Result<IReadOnlyList<ActiveBranchProductResponse>>> Handle(
        GetActiveVendorOffersQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] productIds = [.. request.ProductIds.Where(id => id != Guid.Empty).Distinct()];
        if (request.VendorId == Guid.Empty || productIds.Length == 0)
        {
            return Array.Empty<ActiveBranchProductResponse>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
            SELECT v.[Id] AS {nameof(ActiveBranchProductResponse.VendorId)},
                   vp.[VendorBranchId] AS {nameof(ActiveBranchProductResponse.VendorBranchId)},
                   vp.[ProductId] AS {nameof(ActiveBranchProductResponse.ProductId)},
                   vp.[Id] AS {nameof(ActiveBranchProductResponse.VendorProductId)},
                   NULLIF(vp.[MinimumQuantity], 0) AS {nameof(ActiveBranchProductResponse.MinimumQuantity)}
            FROM [pricing].[VendorProducts] AS vp
            INNER JOIN [pricing].[VendorBranches] AS vb ON vb.[Id] = vp.[VendorBranchId]
            INNER JOIN [pricing].[Vendors] AS v ON v.[Id] = vb.[VendorId]
            WHERE v.[Id] = @VendorId
              AND vp.[ProductId] IN @ProductIds
              AND vp.[IsActive] = 1
              AND vb.[IsActive] = 1
              AND v.[IsActive] = 1;
            """;

        List<ActiveBranchProductResponse> offers = (await connection.QueryAsync<ActiveBranchProductResponse>(
            new CommandDefinition(sql,
                new { request.VendorId, ProductIds = productIds },
                cancellationToken: cancellationToken))).AsList();

        return offers;
    }
}
