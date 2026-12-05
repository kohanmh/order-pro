using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Catalog;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

namespace OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;

internal sealed class GetReservationsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalog)
    : IQueryHandler<GetReservationsQuery, PaginatedResult<ReservationAdminResponse>>
{
    public async Task<Result<PaginatedResult<ReservationAdminResponse>>> Handle(
        GetReservationsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, "");
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string fromSql =
            """
            FROM [inventory].StockReservations AS r
            WHERE (@Status IS NULL OR r.Status = @Status)
            """;
        const string listFromSql =
            """
            FROM [inventory].StockReservations AS r
            INNER JOIN [inventory].Stocks AS s ON s.Id = r.StockId
            INNER JOIN [inventory].Warehouses AS w ON w.Id = s.WarehouseId
            WHERE (@Status IS NULL OR r.Status = @Status)
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {fromSql}", new { request.Status }, cancellationToken: cancellationToken));
        List<ReservationRow> rows = (await connection.QueryAsync<ReservationRow>(new CommandDefinition(
            $"""
            SELECT r.Id, r.StockId, r.OrderItemId, r.Quantity, r.Status, r.ExpiresAtUtc,
                   s.ProductId, s.WarehouseId, w.Name AS WarehouseName
            {listFromSql}
            ORDER BY r.ExpiresAtUtc DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """,
            new { request.Status, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, ProductLookupDto> products =
            await GetStocksQueryHandler.LoadProductsAsync(
                catalog,
                rows.Select(row => row.ProductId),
                cancellationToken);

        return new PaginatedResult<ReservationAdminResponse>(
            [.. rows.Select(row => Map(row, products))],
            page,
            pageSize,
            totalCount);
    }

    internal static ReservationAdminResponse Map(
        ReservationRow row,
        IReadOnlyDictionary<Guid, ProductLookupDto> products)
    {
        products.TryGetValue(row.ProductId, out ProductLookupDto? product);
        return new(
            row.Id,
            row.StockId,
            row.OrderItemId,
            row.Quantity,
            row.Status,
            row.ExpiresAtUtc,
            new ReservationNamedRef(row.ProductId, product?.Name ?? string.Empty),
            new ReservationNamedRef(row.WarehouseId, row.WarehouseName ?? string.Empty));
    }

    internal sealed record ReservationRow(
        Guid Id,
        Guid StockId,
        Guid OrderItemId,
        decimal Quantity,
        string Status,
        DateTime ExpiresAtUtc,
        Guid ProductId,
        Guid WarehouseId,
        string? WarehouseName);
}
