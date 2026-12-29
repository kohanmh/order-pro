using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Transfers.Queries.GetStockTransfers;

internal sealed class GetStockTransfersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStockTransfersQuery, PaginatedResult<StockTransferResponse>>
{
    public async Task<Result<PaginatedResult<StockTransferResponse>>> Handle(
        GetStockTransfersQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        var filter = new { request.Status, request.WarehouseId, Search = search };

        const string fromSql =
            """
            FROM [inventory].[StockTransfers] AS t
            INNER JOIN [inventory].[Warehouses] AS src ON src.[Id] = t.[SourceWarehouseId]
            INNER JOIN [inventory].[Warehouses] AS dest ON dest.[Id] = t.[DestinationWarehouseId]
            WHERE (@Status IS NULL OR t.[Status] = @Status)
              AND (@WarehouseId IS NULL
                   OR t.[SourceWarehouseId] = @WarehouseId
                   OR t.[DestinationWarehouseId] = @WarehouseId)
              AND (
                    @Search IS NULL
                    OR t.[TransferNumber] LIKE N'%' + @Search + N'%'
                    OR t.[Status] LIKE N'%' + @Search + N'%'
                    OR src.[Name] LIKE N'%' + @Search + N'%'
                    OR dest.[Name] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), t.[Id]) LIKE N'%' + @Search + N'%'
                  )
            """;

        string countSql = $"SELECT COUNT(*) {fromSql}";
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            countSql,
            filter,
            cancellationToken: cancellationToken));

        string listSql =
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
            {fromSql}
            ORDER BY t.[CreatedAtUtc] DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<StockTransferMapping.TransferRow> rows = (await connection.QueryAsync<StockTransferMapping.TransferRow>(
            new CommandDefinition(
                listSql,
                new
                {
                    filter.Status,
                    filter.WarehouseId,
                    filter.Search,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<StockTransferResponse>(
            [.. rows.Select(row => StockTransferMapping.Map(row))],
            page,
            pageSize,
            totalCount);
    }
}
