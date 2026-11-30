using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProductIds;

internal sealed class GetActiveBranchProductIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetActiveBranchProductIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetActiveBranchProductIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] branchIds = [.. request.VendorBranchIds.Where(id => id != Guid.Empty).Distinct()];
        Guid[]? productIds = request.ProductIds is null
            ? null
            : [.. request.ProductIds.Where(id => id != Guid.Empty).Distinct()];
        if (branchIds.Length == 0 || productIds is { Length: 0 })
        {
            return Array.Empty<Guid>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT DISTINCT vp.[ProductId]
            FROM [pricing].[VendorProducts] AS vp
            INNER JOIN [pricing].[VendorBranches] AS vb ON vb.[Id] = vp.[VendorBranchId]
            INNER JOIN [pricing].[Vendors] AS v ON v.[Id] = vb.[VendorId]
            WHERE vp.[VendorBranchId] IN @BranchIds
              AND (@HasVendor = 0 OR vb.[VendorId] = @VendorId)
              AND (@HasProducts = 0 OR vp.[ProductId] IN @ProductIds)
              AND vp.[IsActive] = 1
              AND vb.[IsActive] = 1
              AND v.[IsActive] = 1;
            """;
        Guid[] ids = (await connection.QueryAsync<Guid>(new CommandDefinition(
            sql,
            new
            {
                BranchIds = branchIds,
                HasVendor = request.VendorId.HasValue ? 1 : 0,
                VendorId = request.VendorId ?? Guid.Empty,
                HasProducts = productIds is null ? 0 : 1,
                ProductIds = productIds ?? [Guid.Empty]
            },
            cancellationToken: cancellationToken))).ToArray();
        return ids;
    }
}
