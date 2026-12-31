using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Proofs;
using OrderPro.Modules.Ordering.Application.Proofs.Queries.GetProofOfDeliveryByPath;

namespace OrderPro.Modules.Ordering.Infrastructure.Proofs.Queries;

internal sealed partial class ProofsQueryRepository
{
    public Task<GetProofOfDeliveryByPathQueryHandler.ProofPathAccessRow?> GetProofOfDeliveryByPathAsync(string kind, string key, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (1)
                r.DriverId,
                o.UserId AS OwnerId
            FROM [ordering].RouteStops AS s
            INNER JOIN [ordering].DeliveryRoutes AS r ON r.Id = s.RouteId
            INNER JOIN [ordering].Orders AS o ON o.Id = s.OrderId
            WHERE (@Kind = 'Signature' AND s.ProofSignatureObjectKey = @Key)
               OR (@Kind = 'Photo' AND s.ProofPhotoObjectKey = @Key)
        """;
        return executor.QuerySingleOrDefaultAsync<GetProofOfDeliveryByPathQueryHandler.ProofPathAccessRow>(QueryConsistency.Strong, "ordering.proofs.getproofofdeliverybypath", sql, new { Kind = kind, Key = key }, cancellationToken);
    }
}
