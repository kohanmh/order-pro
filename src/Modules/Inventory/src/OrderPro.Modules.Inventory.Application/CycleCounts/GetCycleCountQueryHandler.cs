using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Catalog;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;
using OrderPro.Modules.Inventory.Domain.Documents;

namespace OrderPro.Modules.Inventory.Application.CycleCounts;

internal sealed class GetCycleCountQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalog)
    : IQueryHandler<GetCycleCountQuery, CycleCountDetailResponse>
{
    public async Task<Result<CycleCountDetailResponse>> Handle(
        GetCycleCountQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        GetCycleCountsQueryHandler.CountRow? header =
            await connection.QuerySingleOrDefaultAsync<GetCycleCountsQueryHandler.CountRow>(new CommandDefinition(
                """
                SELECT c.Id, c.CountNumber, c.WarehouseId, c.Status, c.CountedAtUtc, c.PostedAtUtc,
                       (SELECT COUNT(*) FROM [inventory].CycleCountLines l WHERE l.CycleCountId = c.Id) AS LineCount,
                       c.RowVersion,
                       w.Name AS WarehouseName
                FROM [inventory].CycleCounts AS c
                INNER JOIN [inventory].Warehouses AS w ON w.Id = c.WarehouseId
                WHERE c.Id = @CycleCountId;
                """,
                new { request.CycleCountId }, cancellationToken: cancellationToken));

        if (header is null)
        {
            return Result.Failure<CycleCountDetailResponse>(InventoryDocumentErrors.CycleCountNotFound(request.CycleCountId));
        }

        List<CountLineRow> lineRows = (await connection.QueryAsync<CountLineRow>(new CommandDefinition(
            """
            SELECT l.Id, l.LotId, l.CountedQuantity, l.SystemQuantity, l.VarianceQuantity, l.Reason,
                   lot.LotNumber, lot.ProductId
            FROM [inventory].CycleCountLines AS l
            INNER JOIN [inventory].InventoryLots AS lot ON lot.Id = l.LotId
            WHERE l.CycleCountId = @CycleCountId;
            """,
            new { request.CycleCountId }, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, ProductLookupDto> products =
            await GetStocksQueryHandler.LoadProductsAsync(
                catalog,
                lineRows.Select(row => row.ProductId),
                cancellationToken);

        List<CycleCountLineResponse> lines =
        [
            .. lineRows.Select(row =>
            {
                products.TryGetValue(row.ProductId, out ProductLookupDto? product);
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

        return new CycleCountDetailResponse(GetCycleCountsQueryHandler.Map(header), lines);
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
