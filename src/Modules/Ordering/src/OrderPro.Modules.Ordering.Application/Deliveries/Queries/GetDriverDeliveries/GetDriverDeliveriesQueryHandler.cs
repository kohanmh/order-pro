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
            $"""
            SELECT
                a.[Id] AS {nameof(DeliveryAssignmentResponse.Id)},
                a.[OrderId] AS {nameof(DeliveryAssignmentResponse.OrderId)},
                a.[Status] AS {nameof(DeliveryAssignmentResponse.Status)},
                a.[ProofObjectKey] AS {nameof(DeliveryAssignmentResponse.ProofObjectKey)},
                a.[FailureReason] AS {nameof(DeliveryAssignmentResponse.FailureReason)}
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
