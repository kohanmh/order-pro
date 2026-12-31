using OrderPro.Modules.Ordering.Application.Proofs;
using OrderPro.Modules.Ordering.Application.Proofs.Queries.GetProofOfDeliveryByPath;

namespace OrderPro.Modules.Ordering.Application.Proofs.Queries.Persistence;

internal partial interface IProofsQueryRepository
{
    Task<GetProofOfDeliveryByPathQueryHandler.ProofPathAccessRow?> GetProofOfDeliveryByPathAsync(string kind, string key, CancellationToken cancellationToken);
}
