using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Domain.Documents;

namespace OrderPro.Modules.Inventory.Application.Transfers.Queries.GetStockTransfer;

internal sealed class GetStockTransferQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogApi catalog)
    : IQueryHandler<GetStockTransferQuery, StockTransferDetailResponse>
{
    public async Task<Result<StockTransferDetailResponse>> Handle(
        GetStockTransferQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        string headerSql =
            $"""
            SELECT
                t.[Id] AS {nameof(StockTransferMapping.TransferRow.Id)},
                t.[TransferNumber] AS {nameof(StockTransferMapping.TransferRow.TransferNumber)},
                t.[SourceWarehouseId] AS {nameof(StockTransferMapping.TransferRow.SourceWarehouseId)},
                t.[DestinationWarehouseId] AS {nameof(StockTransferMapping.TransferRow.DestinationWarehouseId)},
                t.[Status] AS {nameof(StockTransferMapping.TransferRow.Status)},
                t.[DispatchedAtUtc] AS {nameof(StockTransferMapping.TransferRow.DispatchedAtUtc)},
                t.[ReceivedAtUtc] AS {nameof(StockTransferMapping.TransferRow.ReceivedAtUtc)},
                (SELECT COUNT(*) FROM [inventory].[StockTransferLines] AS l WHERE l.[TransferId] = t.[Id])
                    AS {nameof(StockTransferMapping.TransferRow.LineCount)},
                t.[RowVersion] AS {nameof(StockTransferMapping.TransferRow.RowVersion)},
                src.[Name] AS {nameof(StockTransferMapping.TransferRow.SourceWarehouseName)},
                dest.[Name] AS {nameof(StockTransferMapping.TransferRow.DestinationWarehouseName)}
            FROM [inventory].[StockTransfers] AS t
            INNER JOIN [inventory].[Warehouses] AS src ON src.[Id] = t.[SourceWarehouseId]
            INNER JOIN [inventory].[Warehouses] AS dest ON dest.[Id] = t.[DestinationWarehouseId]
            WHERE t.[Id] = @TransferId;
            """;

        StockTransferMapping.TransferRow? header =
            await connection.QuerySingleOrDefaultAsync<StockTransferMapping.TransferRow>(new CommandDefinition(
                headerSql,
                new { request.TransferId },
                cancellationToken: cancellationToken));

        if (header is null)
        {
            return Result.Failure<StockTransferDetailResponse>(InventoryDocumentErrors.TransferNotFound(request.TransferId));
        }

        string linesSql =
            $"""
            SELECT
                l.[Id] AS {nameof(TransferLineRow.Id)},
                l.[ProductId] AS {nameof(TransferLineRow.ProductId)},
                l.[LotId] AS {nameof(TransferLineRow.LotId)},
                l.[Quantity] AS {nameof(TransferLineRow.Quantity)}
            FROM [inventory].[StockTransferLines] AS l
            WHERE l.[TransferId] = @TransferId;
            """;

        List<TransferLineRow> lineRows = (await connection.QueryAsync<TransferLineRow>(new CommandDefinition(
            linesSql,
            new { request.TransferId },
            cancellationToken: cancellationToken))).AsList();

        Guid[] productIds = [.. lineRows.Select(row => row.ProductId).Where(id => id != Guid.Empty).Distinct()];
        Dictionary<Guid, CatalogProductLookupItem> products = productIds.Length == 0
            ? []
            : (await catalog.LookupProductsAsync(productIds, cancellationToken))
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());

        List<StockTransferLineResponse> lines =
        [
            .. lineRows.Select(row =>
            {
                products.TryGetValue(row.ProductId, out CatalogProductLookupItem? product);
                return new StockTransferLineResponse(
                    row.Id,
                    row.ProductId,
                    row.LotId,
                    row.Quantity,
                    new StockTransferNamedRef(row.ProductId, product?.Name ?? string.Empty));
            })
        ];

        return new StockTransferDetailResponse(StockTransferMapping.Map(header), lines);
    }

    private sealed record TransferLineRow(Guid Id, Guid ProductId, Guid? LotId, decimal Quantity);
}
