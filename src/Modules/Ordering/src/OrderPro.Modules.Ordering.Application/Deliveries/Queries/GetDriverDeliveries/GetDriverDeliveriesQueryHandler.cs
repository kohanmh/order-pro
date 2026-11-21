using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Deliveries;
using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.Application.Deliveries.Queries.GetDriverDeliveries;

internal sealed class GetDriverDeliveriesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetDriverDeliveriesQuery, IReadOnlyList<DeliveryAssignmentResponse>>
{
    public async Task<Result<IReadOnlyList<DeliveryAssignmentResponse>>> Handle(
        GetDriverDeliveriesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                a.Id,
                a.OrderId,
                a.Status,
                a.ProofObjectKey,
                a.FailureReason
            FROM [ordering].DeliveryAssignments AS a
            WHERE a.DriverId = @DriverId
            ORDER BY a.AssignedAtUtc DESC
            """;

        List<DeliveryAssignmentResponse> rows = (await connection.QueryAsync<DeliveryAssignmentResponse>(
            sql,
            new { request.DriverId })).AsList();
        return rows
            .Select(row => row with { Status = OrderingStatusDisplay.Delivery(row.Status) })
            .ToArray();
    }
}
