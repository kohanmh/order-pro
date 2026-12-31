using OrderPro.Modules.Ordering.Application.Proofs.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Proofs;
using OrderPro.Modules.Ordering.Application.Proofs;

namespace OrderPro.Modules.Ordering.Application.Proofs.Queries.GetProofOfDeliveryByPath;

internal sealed class GetProofOfDeliveryByPathQueryHandler(
    IProofsQueryRepository repository,
    IProofObjectStore? store = null)
    : IQueryHandler<GetProofOfDeliveryByPathQuery, ProofDownload>
{
    public async Task<Result<ProofDownload>> Handle(
        GetProofOfDeliveryByPathQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (store is null || request.UserId == Guid.Empty)
        {
            return Result.Failure<ProofDownload>(
                store is null ? ProofErrors.StoreUnavailable : ProofErrors.NotFound);
        }

        string normalized = (request.ProofPath ?? string.Empty).TrimStart('/');
        ProofKind kind;
        if (normalized.StartsWith("signatures/", StringComparison.Ordinal))
        {
            kind = ProofKind.Signature;
        }
        else if (normalized.StartsWith("photos/", StringComparison.Ordinal))
        {
            kind = ProofKind.Photo;
        }
        else
        {
            return Result.Failure<ProofDownload>(ProofErrors.NotFound);
        }

        Result<string> key = ProofOfDeliveryDeletionJob.ValidateName("proof_of_delivery/" + normalized, kind);
        if (key.IsFailure)
        {
            return Result.Failure<ProofDownload>(ProofErrors.NotFound);
        }

        ProofPathAccessRow? row = await repository.GetProofOfDeliveryByPathAsync(kind.ToString(), key.Value, cancellationToken);
        if (row is null || !ProofAccessPolicy.CanRead(request.UserId, request.IsAdmin, row.DriverId, row.OwnerId))
        {
            return Result.Failure<ProofDownload>(ProofErrors.NotFound);
        }

        return await ProofDownloadOpener.OpenAsync(store, key.Value, kind, cancellationToken);
    }

    internal sealed record ProofPathAccessRow(Guid DriverId, Guid OwnerId);
}
