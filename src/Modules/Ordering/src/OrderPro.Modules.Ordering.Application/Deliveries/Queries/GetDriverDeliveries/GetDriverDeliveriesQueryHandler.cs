using OrderPro.Modules.Ordering.Domain;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Deliveries.Queries.GetDriverDeliveries;

internal sealed class GetDriverDeliveriesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetDriverDeliveriesQuery, IReadOnlyList<DeliveryAssignmentResponse>>
{
    public async Task<Result<IReadOnlyList<DeliveryAssignmentResponse>>> Handle(
        GetDriverDeliveriesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                a.[Id],
                a.[OrderId],
                a.[Status],
                a.[ProofObjectKey],
                a.[FailureReason]
            FROM [ordering].DeliveryAssignments AS a
            WHERE a.[DriverId] = @DriverId
            ORDER BY a.[AssignedAtUtc] DESC
            """;

        List<DeliveryAssignmentResponse> rows = (await connection.QueryAsync<DeliveryAssignmentResponse>(
            new CommandDefinition(sql, new { request.DriverId }, cancellationToken: cancellationToken))).AsList();

        return rows
            .Select(row => row with { Status = OrderingStatusDisplay.Delivery(row.Status) })
            .ToArray();
    }
}
