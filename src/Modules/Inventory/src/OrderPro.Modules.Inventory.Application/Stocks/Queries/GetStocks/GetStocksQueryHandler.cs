using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

internal sealed class GetStocksQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalog)
    : IQueryHandler<GetStocksQuery, PaginatedResult<StockAdminResponse>>
{
    public async Task<Result<PaginatedResult<StockAdminResponse>>> Handle(
        GetStocksQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize < 1 ? 10 : request.PageSize;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [inventory].Stocks AS s
            WHERE (@WarehouseId IS NULL OR s.WarehouseId = @WarehouseId)
              AND (@ProductId IS NULL OR s.ProductId = @ProductId)
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        var filter = new { request.WarehouseId, request.ProductId };
        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, filter);

        string dataSql =
            $"""
            SELECT
                s.Id,
                s.ProductId,
                s.WarehouseId,
                s.OnHandQuantity AS OnHand,
                s.ReservedQuantity AS Reserved,
                s.QuarantinedQuantity AS Quarantined,
                CASE WHEN s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity < 0
                    THEN CAST(0 AS decimal(12,2))
                    ELSE s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity
                END AS Available,
                s.IsActive,
                s.RowVersion
            {baseSql}
            ORDER BY s.WarehouseId, s.ProductId, s.Id
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            request.WarehouseId,
            request.ProductId,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<StockRow> rows = (await connection.QueryAsync<StockRow>(dataSql, parameters)).AsList();
        IReadOnlyDictionary<Guid, string> names = await LoadProductNamesAsync(
            catalog,
            rows.Select(row => row.ProductId),
            cancellationToken);
        var items = rows.Select(row => Map(row, names)).ToList();

        return new PaginatedResult<StockAdminResponse>(items, page, pageSize, totalCount);
    }

    internal static StockAdminResponse Map(
        StockRow row,
        IReadOnlyDictionary<Guid, string>? productNames = null)
    {
        StockNamedRef? product = productNames is null
            ? null
            : new StockNamedRef(row.ProductId, productNames.GetValueOrDefault(row.ProductId, string.Empty));

        return new StockAdminResponse(
            row.Id,
            row.ProductId,
            row.WarehouseId,
            row.OnHand,
            row.Reserved,
            row.Quarantined,
            row.Available,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion),
            product);
    }

    private static async Task<IReadOnlyDictionary<Guid, string>> LoadProductNamesAsync(
        ICatalogClient catalog,
        IEnumerable<Guid> productIds,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, string>();
        }

        IReadOnlyList<ProductLookupDto> products = await catalog.GetProductsAsync(ids, cancellationToken);
        return products
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);
    }

    internal sealed record StockRow(
        Guid Id,
        Guid ProductId,
        Guid WarehouseId,
        decimal OnHand,
        decimal Reserved,
        decimal Quarantined,
        decimal Available,
        bool IsActive,
        byte[] RowVersion);
}
