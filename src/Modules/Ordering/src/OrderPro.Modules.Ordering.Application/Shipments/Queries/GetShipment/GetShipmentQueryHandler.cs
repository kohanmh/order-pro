using OrderPro.Modules.Ordering.Domain.Shipments;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Shipments;
using OrderPro.Modules.Ordering.Application.Shipments.Queries;

namespace OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipment;

internal sealed class GetShipmentQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetShipmentQuery, ShipmentResponse>
{
    public async Task<Result<ShipmentResponse>> Handle(
        GetShipmentQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                s.[Id],
                s.[ShipmentNumber],
                s.[OrderId],
                s.[RouteStopId],
                s.[WarehouseId],
                s.[WarehouseCode],
                s.[Status],
                s.[PackedAtUtc],
                s.[ShippedAtUtc],
                s.[DeliveredAtUtc],
                s.[RowVersion]
            FROM [ordering].Shipments AS s
            WHERE s.Id = @ShipmentId;
            """;

        ShipmentRow? row = await connection.QuerySingleOrDefaultAsync<ShipmentRow>(
            new CommandDefinition(sql, new { request.ShipmentId }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<ShipmentResponse>(ShipmentErrors.NotFound(request.ShipmentId));
        }

        IReadOnlyList<ShipmentResponse> composed = await ShipmentReadComposer.LoadAsync(connection, [row], cancellationToken);
        return composed[0];
    }
}
