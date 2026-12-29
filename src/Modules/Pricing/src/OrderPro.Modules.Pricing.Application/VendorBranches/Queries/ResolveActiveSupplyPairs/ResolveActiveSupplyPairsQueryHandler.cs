using System.Text.Json;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.ResolveActiveSupplyPairs;

internal sealed class ResolveActiveSupplyPairsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ResolveActiveSupplyPairsQuery, IReadOnlyList<ActiveSupplyPairResponse>>
{
    public async Task<Result<IReadOnlyList<ActiveSupplyPairResponse>>> Handle(
        ResolveActiveSupplyPairsQuery request,
        CancellationToken cancellationToken)
    {
        SupplyPairRequest[] pairs =
        [
            .. (request.Pairs ?? [])
                .Where(pair => pair.ProductId != Guid.Empty
                    && pair.VendorBranchId != Guid.Empty
                    && pair.VendorId != Guid.Empty)
                .Distinct()
        ];
        if (pairs.Length == 0)
        {
            return Array.Empty<ActiveSupplyPairResponse>();
        }

        if (pairs.Length > 500)
        {
            return Result.Failure<IReadOnlyList<ActiveSupplyPairResponse>>(PricingErrors.BulkSizeInvalid);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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

        SupplyRow[] rows =
        [
            .. await connection.QueryAsync<SupplyRow>(
                new CommandDefinition(
                    sql,
                    new { Pairs = JsonSerializer.Serialize(pairs) },
                    cancellationToken: cancellationToken))
        ];

        var matches = rows
            .GroupBy(row => (row.ProductId, row.VendorBranchId, row.VendorId))
            .ToDictionary(group => group.Key, group => group.ToArray());

        ActiveSupplyPairResponse[] offers =
        [
            .. pairs.Select(pair =>
            {
                if (!matches.TryGetValue((pair.ProductId, pair.VendorBranchId, pair.VendorId), out SupplyRow[]? found)
                    || found.Length == 0)
                {
                    return new ActiveSupplyPairResponse(
                        pair.ProductId, pair.VendorId, pair.VendorBranchId, Guid.Empty, null, "missing");
                }

                if (found.Length > 1)
                {
                    return new ActiveSupplyPairResponse(
                        pair.ProductId, pair.VendorId, pair.VendorBranchId, Guid.Empty, null, "ambiguous");
                }

                SupplyRow row = found[0];
                return new ActiveSupplyPairResponse(
                    pair.ProductId,
                    pair.VendorId,
                    pair.VendorBranchId,
                    row.VendorProductId,
                    row.MinimumQuantity,
                    "active");
            })
        ];

        return offers;
    }

    private sealed record SupplyRow(
        Guid ProductId,
        Guid VendorBranchId,
        Guid VendorId,
        Guid VendorProductId,
        int? MinimumQuantity);
}
