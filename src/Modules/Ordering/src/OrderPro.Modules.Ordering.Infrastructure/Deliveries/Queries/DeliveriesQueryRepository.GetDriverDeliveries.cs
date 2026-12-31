using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Deliveries;
using OrderPro.Modules.Ordering.Application.Deliveries.Queries.GetDriverDeliveries;


namespace OrderPro.Modules.Ordering.Infrastructure.Deliveries.Queries;

internal sealed partial class DeliveriesQueryRepository
{
    public Task<(IReadOnlyList<DeliveryAssignmentResponse> rows, IReadOnlyList<GetDriverDeliveriesQueryHandler.GiftRow> gifts)> GetDriverDeliveriesAsync(Guid driverId, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                a.[Id] AS {nameof(DeliveryAssignmentResponse.Id)},
                a.[OrderId] AS {nameof(DeliveryAssignmentResponse.OrderId)},
                a.[Status] AS {nameof(DeliveryAssignmentResponse.Status)},
                a.[ProofObjectKey] AS {nameof(DeliveryAssignmentResponse.ProofObjectKey)},
                a.[FailureReason] AS {nameof(DeliveryAssignmentResponse.FailureReason)}
            FROM [ordering].DeliveryAssignments AS a
            WHERE a.[DriverId] = @DriverId
            ORDER BY a.[AssignedAtUtc] DESC;

            SELECT l.OrderId, l.Id AS OrderLineId, l.ProductId, l.ProductNameSnapshot AS Name,
                l.Quantity, l.UnitSnapshot AS Unit, l.PricingReference AS GiftReference
            FROM [ordering].OrderLines AS l
            WHERE l.PricingSource = N'volume_gift'
              AND EXISTS (SELECT 1 FROM [ordering].DeliveryAssignments AS a
                  WHERE a.OrderId = l.OrderId AND a.DriverId = @DriverId)
            ORDER BY l.Id;
            """;
        return executor.QueryBatchAsync(QueryConsistency.Strong, "ordering.deliveries.getdriverdeliveries", sql, new { DriverId = driverId },
            QueryResultSet.Read<DeliveryAssignmentResponse>().Then(QueryResultSet.Read<GetDriverDeliveriesQueryHandler.GiftRow>()), cancellationToken);
    }
}
