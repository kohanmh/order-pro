using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Catalog;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStock;

internal sealed class GetStockQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalog)
    : IQueryHandler<GetStockQuery, StockAdminResponse>
{
    public async Task<Result<StockAdminResponse>> Handle(
        GetStockQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        string sql =
            $"""
            {GetStocksQueryHandler.SelectSql}
            WHERE s.Id = @StockId;
            """;

        GetStocksQueryHandler.StockRow? row = await connection.QuerySingleOrDefaultAsync<GetStocksQueryHandler.StockRow>(new CommandDefinition(
            sql,
            new { request.StockId }, cancellationToken: cancellationToken));

        if (row is null)
        {
            return Result.Failure<StockAdminResponse>(StockErrors.NotFound(request.StockId));
        }

        IReadOnlyDictionary<Guid, ProductLookupDto> products = await GetStocksQueryHandler.LoadProductsAsync(
            catalog,
            [row.ProductId],
            cancellationToken);

        return GetStocksQueryHandler.Map(row, products);
    }
}
