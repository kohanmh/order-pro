using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Proofs;
using OrderPro.Modules.Ordering.Application.Proofs;

namespace OrderPro.Modules.Ordering.Application.Proofs.Commands.UploadProofOfDelivery;

internal sealed class UploadProofOfDeliveryCommandHandler(IProofObjectStore? store = null)
    : ICommandHandler<UploadProofOfDeliveryCommand, ProofUploadResponse>
{
    private const long MaximumBytes = 10 * 1024 * 1024;

    public async Task<Result<ProofUploadResponse>> Handle(
        UploadProofOfDeliveryCommand request,
        CancellationToken cancellationToken)
    {
        if (store is null)
        {
            return Result.Failure<ProofUploadResponse>(ProofErrors.StoreUnavailable);
        }

        string normalized = (request.ContentType ?? string.Empty).ToLowerInvariant();
        string extension = normalized switch
        {
            "image/jpeg" => ".jpg",
            "image/png" => ".png",
            "image/webp" => ".webp",
            _ => string.Empty
        };
        if (extension.Length == 0)
        {
            return Result.Failure<ProofUploadResponse>(ProofErrors.ContentTypeInvalid);
        }

        if (request.Length <= 0 || request.Length > MaximumBytes || request.Content.LongLength != request.Length)
        {
            return Result.Failure<ProofUploadResponse>(
                request.Content.LongLength != request.Length ? ProofErrors.ContentInvalid : ProofErrors.SizeInvalid);
        }

        if (!HasImageSignature(request.Content, normalized))
        {
            return Result.Failure<ProofUploadResponse>(ProofErrors.ContentInvalid);
        }

        string key = $"proof_of_delivery/photos/{Guid.NewGuid():N}{extension}";
        await using var content = new MemoryStream(request.Content, writable: false);
        Result written = await store.WriteAsync(key, content, cancellationToken);
        return written.IsFailure
            ? Result.Failure<ProofUploadResponse>(written.Error)
            : new ProofUploadResponse(key, normalized, request.Length);
    }

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];

    private static bool HasImageSignature(byte[] value, string contentType) =>
        contentType switch
        {
            "image/jpeg" => value.Length >= 3 && value[0] == 0xff && value[1] == 0xd8 && value[2] == 0xff,
            "image/png" => value.Length >= 8 && value.AsSpan(0, 8).SequenceEqual(PngSignature),
            "image/webp" => value.Length >= 12
                && value.AsSpan(0, 4).SequenceEqual("RIFF"u8)
                && value.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };
}
