using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Abstractions.Proofs;

namespace OrderPro.Modules.Ordering.Application.Proofs.Queries.GetProofOfDeliveryByStop;

public sealed record GetProofOfDeliveryByStopQuery(
    Guid StopId,
    string Kind,
    Guid UserId,
    bool IsAdmin) : IQuery<ProofDownload>;
