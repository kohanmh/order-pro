using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Abstractions.Proofs;

namespace OrderPro.Modules.Ordering.Application.Proofs.Queries.GetProofOfDeliveryByPath;

public sealed record GetProofOfDeliveryByPathQuery(
    string ProofPath,
    Guid UserId,
    bool IsAdmin) : IQuery<ProofDownload>;
