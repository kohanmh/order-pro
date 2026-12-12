using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Domain.Documents;

namespace OrderPro.Modules.Inventory.Application.CycleCounts.Queries.GetCycleCount;

internal sealed class GetCycleCountQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogApi catalog)
    : IQueryHandler<GetCycleCountQuery, CycleCountDetailResponse>
{
    public async Task<Result<CycleCountDetailResponse>> Handle(
        GetCycleCountQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        string headerSql =
            $"""
            SELECT
                c.[Id] AS {nameof(CycleCountMapping.CountRow.Id)},
                c.[CountNumber] AS {nameof(CycleCountMapping.CountRow.CountNumber)},
                c.[WarehouseId] AS {nameof(CycleCountMapping.CountRow.WarehouseId)},
                c.[Status] AS {nameof(CycleCountMapping.CountRow.Status)},
                c.[CountedAtUtc] AS {nameof(CycleCountMapping.CountRow.CountedAtUtc)},
                c.[PostedAtUtc] AS {nameof(CycleCountMapping.CountRow.PostedAtUtc)},
                (SELECT COUNT(*) FROM [inventory].[CycleCountLines] AS l WHERE l.[CycleCountId] = c.[Id])
                    AS {nameof(CycleCountMapping.CountRow.LineCount)},
                c.[RowVersion] AS {nameof(CycleCountMapping.CountRow.RowVersion)},
                w.[Name] AS {nameof(CycleCountMapping.CountRow.WarehouseName)}
            FROM [inventory].[CycleCounts] AS c
            INNER JOIN [inventory].[Warehouses] AS w ON w.[Id] = c.[WarehouseId]
            WHERE c.[Id] = @CycleCountId;
            """;

        CycleCountMapping.CountRow? header =
            await connection.QuerySingleOrDefaultAsync<CycleCountMapping.CountRow>(new CommandDefinition(
                headerSql,
                new { request.CycleCountId },
                cancellationToken: cancellationToken));

        if (header is null)
        {
            return Result.Failure<CycleCountDetailResponse>(InventoryDocumentErrors.CycleCountNotFound(request.CycleCountId));
        }

        string linesSql =
            $"""
            SELECT
                l.[Id] AS {nameof(CountLineRow.Id)},
                l.[LotId] AS {nameof(CountLineRow.LotId)},
                l.[CountedQuantity] AS {nameof(CountLineRow.CountedQuantity)},
                l.[SystemQuantity] AS {nameof(CountLineRow.SystemQuantity)},
                l.[VarianceQuantity] AS {nameof(CountLineRow.VarianceQuantity)},
                l.[Reason] AS {nameof(CountLineRow.Reason)},
                lot.[LotNumber] AS {nameof(CountLineRow.LotNumber)},
                lot.[ProductId] AS {nameof(CountLineRow.ProductId)}
            FROM [inventory].[CycleCountLines] AS l
            INNER JOIN [inventory].[InventoryLots] AS lot ON lot.[Id] = l.[LotId]
            WHERE l.[CycleCountId] = @CycleCountId;
            """;

        List<CountLineRow> lineRows = (await connection.QueryAsync<CountLineRow>(new CommandDefinition(
            linesSql,
            new { request.CycleCountId },
            cancellationToken: cancellationToken))).AsList();

        Guid[] productIds = [.. lineRows.Select(row => row.ProductId).Where(id => id != Guid.Empty).Distinct()];
        Dictionary<Guid, CatalogProductLookupItem> products = productIds.Length == 0
            ? []
            : (await catalog.LookupProductsAsync(productIds, cancellationToken))
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());

        List<CycleCountLineResponse> lines =
        [
            .. lineRows.Select(row =>
            {
                products.TryGetValue(row.ProductId, out CatalogProductLookupItem? product);
                return new CycleCountLineResponse(
                    row.Id,
                    row.LotId,
                    row.CountedQuantity,
                    row.SystemQuantity,
                    row.VarianceQuantity,
                    row.Reason,
                    row.LotNumber,
                    new CycleCountNamedRef(row.ProductId, product?.Name ?? string.Empty));
            })
        ];

        return new CycleCountDetailResponse(CycleCountMapping.Map(header), lines);
    }

    private sealed record CountLineRow(
        Guid Id,
        Guid LotId,
        decimal CountedQuantity,
        decimal? SystemQuantity,
        decimal? VarianceQuantity,
        string Reason,
        string LotNumber,
        Guid ProductId);
}
