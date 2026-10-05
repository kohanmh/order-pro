using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservation;

internal sealed class GetReservationQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetReservationQuery, ReservationAdminResponse>
{
    public async Task<Result<ReservationAdminResponse>> Handle(
        GetReservationQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT r.Id, r.StockId, r.OrderItemId, r.Quantity, r.Status, r.ExpiresAtUtc
            FROM [inventory].StockReservations AS r
            WHERE r.Id = @ReservationId;
            """;

        ReservationAdminResponse? row = await connection.QuerySingleOrDefaultAsync<ReservationAdminResponse>(
            sql,
            new { request.ReservationId });

        return row is null
            ? Result.Failure<ReservationAdminResponse>(StockErrors.ReservationNotFound(request.ReservationId))
            : row;
    }
}