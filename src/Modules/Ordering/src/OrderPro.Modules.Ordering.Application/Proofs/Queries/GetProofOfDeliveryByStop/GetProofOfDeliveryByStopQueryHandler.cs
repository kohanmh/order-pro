using OrderPro.Modules.Ordering.Application.Proofs.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;
using OrderPro.Modules.Ordering.Application.Abstractions.Proofs;

namespace OrderPro.Modules.Ordering.Application.Proofs.Queries.GetProofOfDeliveryByStop;

internal sealed class GetProofOfDeliveryByStopQueryHandler(
    IProofsQueryRepository repository,
    IProofObjectStore? store = null)
    : IQueryHandler<GetProofOfDeliveryByStopQuery, ProofDownload>
{
    public async Task<Result<ProofDownload>> Handle(
        GetProofOfDeliveryByStopQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (store is null)
        {
            return Result.Failure<ProofDownload>(ProofErrors.StoreUnavailable);
        }

        if (request.UserId == Guid.Empty || !ProofKindParser.TryParse(request.Kind, out ProofKind kind))
        {
            return Result.Failure<ProofDownload>(ProofErrors.NotFound);
        }

        ProofStopAccessRow? row = await repository.GetProofOfDeliveryByStopAsync(request.StopId, cancellationToken);
        if (row is null || !ProofAccessPolicy.CanRead(request.UserId, request.IsAdmin, row.DriverId, row.OwnerId))
        {
            return Result.Failure<ProofDownload>(ProofErrors.NotFound);
        }

        string? key = kind == ProofKind.Signature ? row.ProofSignatureObjectKey : row.ProofPhotoObjectKey;
        return await ProofDownloadOpener.OpenAsync(store, key, kind, cancellationToken);
    }

    internal sealed record ProofStopAccessRow(
        string? ProofSignatureObjectKey,
        string? ProofPhotoObjectKey,
        Guid DriverId,
        Guid OwnerId);
}
