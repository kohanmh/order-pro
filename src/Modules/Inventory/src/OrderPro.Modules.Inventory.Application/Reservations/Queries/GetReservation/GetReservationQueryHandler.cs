using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Catalog;
using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservation;

internal sealed class GetReservationQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalog)
    : IQueryHandler<GetReservationQuery, ReservationAdminResponse>
{
    public async Task<Result<ReservationAdminResponse>> Handle(
        GetReservationQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT r.Id, r.StockId, r.OrderItemId, r.Quantity, r.Status, r.ExpiresAtUtc,
                   s.ProductId, s.WarehouseId, w.Name AS WarehouseName
            FROM [inventory].StockReservations AS r
            INNER JOIN [inventory].Stocks AS s ON s.Id = r.StockId
            INNER JOIN [inventory].Warehouses AS w ON w.Id = s.WarehouseId
            WHERE r.Id = @ReservationId;
            """;

        GetReservationsQueryHandler.ReservationRow? row =
            await connection.QuerySingleOrDefaultAsync<GetReservationsQueryHandler.ReservationRow>(new CommandDefinition(
                sql,
                new { request.ReservationId }, cancellationToken: cancellationToken));

        if (row is null)
        {
            return Result.Failure<ReservationAdminResponse>(StockErrors.ReservationNotFound(request.ReservationId));
        }

        IReadOnlyDictionary<Guid, ProductLookupDto> products =
            await GetStocksQueryHandler.LoadProductsAsync(catalog, [row.ProductId], cancellationToken);

        return GetReservationsQueryHandler.Map(row, products);
    }
}
