using OrderPro.Modules.Ordering.Domain.Shipments;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Shipments;
using OrderPro.Modules.Ordering.Application.Shipments.Queries;

namespace OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipments;

internal sealed class GetShipmentsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetShipmentsQuery, IReadOnlyList<ShipmentResponse>>
{
    public async Task<Result<IReadOnlyList<ShipmentResponse>>> Handle(
        GetShipmentsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse(request.Status, true, out ShipmentStatus parsed))
        {
            status = parsed.ToString();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                s.Id,
                s.ShipmentNumber,
                s.OrderId,
                s.RouteStopId,
                s.WarehouseId,
                s.WarehouseCode,
                s.Status,
                s.PackedAtUtc,
                s.ShippedAtUtc,
                s.DeliveredAtUtc,
                s.RowVersion
            FROM [ordering].Shipments AS s
            WHERE (@OrderId IS NULL OR s.OrderId = @OrderId)
              AND (@Status IS NULL OR s.Status = @Status)
            ORDER BY s.CreatedAtUtc DESC, s.Id DESC;
            """;

        List<ShipmentRow> rows = (await connection.QueryAsync<ShipmentRow>(
            new CommandDefinition(sql,
            new { request.OrderId, Status = status }, cancellationToken: cancellationToken))).AsList();
        return (await ShipmentReadComposer.LoadAsync(connection, rows, cancellationToken)).ToArray();
    }
}
