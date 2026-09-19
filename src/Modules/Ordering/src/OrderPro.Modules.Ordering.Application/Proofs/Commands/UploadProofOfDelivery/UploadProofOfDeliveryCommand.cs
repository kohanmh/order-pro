using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Proofs;

namespace OrderPro.Modules.Ordering.Application.Proofs.Commands.UploadProofOfDelivery;

public sealed record UploadProofOfDeliveryCommand(
    byte[] Content,
    string? ContentType,
    long Length) : ICommand<ProofUploadResponse>;
