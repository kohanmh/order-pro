using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Media;

public interface IPushMediaStore
{
    Task<Result<PushMediaSaveResult>> SaveAsync(
        PushMediaKind kind,
        byte[] content,
        string fileName,
        byte[] poster,
        string? posterName,
        CancellationToken cancellationToken = default);

    Task<Result<PushMediaSaveResult>> SaveBannerImageAsync(
        byte[] content,
        string fileName,
        CancellationToken cancellationToken = default);

    MediaAsset? TryOpen(string key);

    bool Exists(string key);
}

public sealed record MediaAsset(Stream Content, string ContentType);

public sealed record PushMediaSaveResult(
    string MediaObjectKey,
    string? PosterObjectKey,
    string MediaType,
    string PublicAssetWarning);
