using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Proofs;
using OrderPro.Modules.Ordering.Application.Proofs.Queries.GetProofOfDeliveryByStop;

namespace OrderPro.Modules.Ordering.Infrastructure.Proofs.Queries;

internal sealed partial class ProofsQueryRepository
{
    public Task<GetProofOfDeliveryByStopQueryHandler.ProofStopAccessRow?> GetProofOfDeliveryByStopAsync(Guid stopId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                s.[ProofSignatureObjectKey],
                s.[ProofPhotoObjectKey],
                r.[DriverId],
                o.[UserId] AS OwnerId
            FROM [ordering].RouteStops AS s
            INNER JOIN [ordering].DeliveryRoutes AS r ON r.Id = s.RouteId
            INNER JOIN [ordering].Orders AS o ON o.Id = s.OrderId
            WHERE s.[Id] = @StopId
        """;
        return executor.QuerySingleOrDefaultAsync<GetProofOfDeliveryByStopQueryHandler.ProofStopAccessRow>(QueryConsistency.Strong, "ordering.proofs.getproofofdeliverybystop", sql, new { StopId = stopId }, cancellationToken);
    }
}
