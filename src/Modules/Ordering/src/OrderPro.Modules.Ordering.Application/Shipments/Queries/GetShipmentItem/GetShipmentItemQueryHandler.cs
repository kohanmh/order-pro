using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Shipments;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipmentItem;

internal sealed class GetShipmentItemQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetShipmentItemQuery, ShipmentItemLookupResponse>
{
    public async Task<Result<ShipmentItemLookupResponse>> Handle(
        GetShipmentItemQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                i.Id,
                i.ShipmentId,
                s.OrderId,
                i.OrderLineId,
                s.RouteStopId,
                s.Status AS ShipmentStatus,
                i.Quantity,
                i.DeliveredQuantity,
                i.DamagedQuantity,
                s.WarehouseId
            FROM [ordering].ShipmentItems AS i
            INNER JOIN [ordering].Shipments AS s ON s.Id = i.ShipmentId
            WHERE i.Id = @ShipmentItemId;
            """;

        ShipmentItemLookupResponse? row = await connection.QuerySingleOrDefaultAsync<ShipmentItemLookupResponse>(
            new CommandDefinition(sql, new { request.ShipmentItemId }, cancellationToken: cancellationToken));

        return row is null
            ? Result.Failure<ShipmentItemLookupResponse>(ShipmentErrors.ItemNotFound(request.ShipmentItemId))
            : row with { ShipmentStatus = OrderingStatusDisplay.Shipment(row.ShipmentStatus) };
    }
}
