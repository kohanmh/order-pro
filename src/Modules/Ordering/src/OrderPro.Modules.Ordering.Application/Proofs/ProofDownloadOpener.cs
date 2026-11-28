using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Proofs;

namespace OrderPro.Modules.Ordering.Application.Proofs;

internal static class ProofDownloadOpener
{
    public static async Task<Result<ProofDownload>> OpenAsync(
        IProofObjectStore store,
        string? objectKey,
        ProofKind kind,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(objectKey))
        {
            return Result.Failure<ProofDownload>(ProofErrors.NotFound);
        }

        Result<string> name = ProofOfDeliveryDeletionJob.ValidateName(objectKey, kind);
        if (name.IsFailure)
        {
            return Result.Failure<ProofDownload>(ProofErrors.NotFound);
        }

        Result<Stream> opened = await store.OpenReadAsync(name.Value, cancellationToken);
        if (opened.IsFailure)
        {
            return Result.Failure<ProofDownload>(opened.Error);
        }

        string extension = Path.GetExtension(name.Value).ToLowerInvariant();
        string contentType = extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };
        return new ProofDownload(
            opened.Value,
            contentType,
            $"proof-of-delivery-{kind.ToString().ToLowerInvariant()}{extension}");
    }
}
