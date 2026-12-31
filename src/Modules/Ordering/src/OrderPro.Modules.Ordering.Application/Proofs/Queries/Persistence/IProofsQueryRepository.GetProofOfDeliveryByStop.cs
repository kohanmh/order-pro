using OrderPro.Modules.Ordering.Application.Proofs;
using OrderPro.Modules.Ordering.Application.Proofs.Queries.GetProofOfDeliveryByStop;

namespace OrderPro.Modules.Ordering.Application.Proofs.Queries.Persistence;

internal partial interface IProofsQueryRepository
{
    Task<GetProofOfDeliveryByStopQueryHandler.ProofStopAccessRow?> GetProofOfDeliveryByStopAsync(Guid stopId, CancellationToken cancellationToken);
}
