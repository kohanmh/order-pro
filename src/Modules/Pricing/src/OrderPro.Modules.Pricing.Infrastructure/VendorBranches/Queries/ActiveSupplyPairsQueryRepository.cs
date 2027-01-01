using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.ResolveActiveSupplyPairs;
using SupplyRow = OrderPro.Modules.Pricing.Application.VendorBranches.Queries.ResolveActiveSupplyPairs.ResolveActiveSupplyPairsQueryHandler.SupplyRow;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorBranches.Queries;

internal sealed class ActiveSupplyPairsQueryRepository(IDapperQueryExecutor<PricingQueryModule> executor) : IActiveSupplyPairsQueryRepository
{
    public Task<IReadOnlyList<SupplyRow>> ReadAsync(SupplyPairRequest[] pairs, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                pair.ProductId,
                pair.VendorBranchId,
                pair.VendorId,
                vp.Id AS VendorProductId,
                NULLIF(vp.MinimumQuantity, 0) AS MinimumQuantity
            FROM OPENJSON(@Pairs)
            WITH (
                ProductId uniqueidentifier '$.ProductId',
                VendorBranchId uniqueidentifier '$.VendorBranchId',
                VendorId uniqueidentifier '$.VendorId'
            ) AS pair
            INNER JOIN [pricing].VendorProducts AS vp
                ON vp.ProductId = pair.ProductId
                AND vp.VendorBranchId = pair.VendorBranchId
            INNER JOIN [pricing].VendorBranches AS vb
                ON vb.Id = vp.VendorBranchId
                AND vb.VendorId = pair.VendorId
            INNER JOIN [pricing].Vendors AS v ON v.Id = vb.VendorId
            WHERE vp.IsActive = 1
              AND vb.IsActive = 1
              AND v.IsActive = 1
            """;

        return executor.QueryAsync<SupplyRow>(QueryConsistency.Strong, "pricing.ResolveActiveSupplyPairs", sql, new { Pairs = JsonSerializer.Serialize(pairs) }, cancellationToken);
    }
}
