using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Media;

namespace OrderPro.Modules.Engagement.Infrastructure.Media;

internal sealed class PushMediaStore : IPushMediaStore
{
    private readonly string _root;
    private readonly string _pushCampaignFolder;
    private readonly string _bannerFolder;

    public PushMediaStore(string root, IOptions<StorageOptions> storageOptions)
    {
        _root = Path.GetFullPath(root);
        Directory.CreateDirectory(_root);

        StorageOptions storage = storageOptions.Value;
        _pushCampaignFolder = storage.ResolveFolder(StorageFolderKeys.PushCampaign) ?? "push_campaigns";
        _bannerFolder = storage.ResolveFolder(StorageFolderKeys.Banner) ?? "banners";
    }

    public async Task<Result<PushMediaSaveResult>> SaveAsync(
        PushMediaKind kind,
        byte[] content,
        string fileName,
        byte[] poster,
        string? posterName,
        CancellationToken cancellationToken = default)
    {
        byte[] posterBytes = poster ?? [];
        Result validation = PushMediaPolicy.Validate(kind, fileName, content, posterName, posterBytes);
        if (validation.IsFailure)
        {
            return Result.Failure<PushMediaSaveResult>(validation.Error);
        }

        string key = await WriteAsync(content, Path.GetExtension(fileName).ToLowerInvariant(), _pushCampaignFolder, cancellationToken);
        string? posterKey = posterBytes.Length == 0
            ? null
            : await WriteAsync(posterBytes, Path.GetExtension(posterName ?? string.Empty).ToLowerInvariant(), _pushCampaignFolder, cancellationToken);

        return new PushMediaSaveResult(key, posterKey, kind.ToString(), PushMediaPolicy.PublicAssetWarning);
    }

    public MediaAsset? TryOpen(string key)
    {
        string? path = Resolve(key);
        if (path is null || !File.Exists(path))
        {
            return null;
        }

        return new MediaAsset(
            File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read),
            ContentType(Path.GetExtension(path)));
    }

    public bool Exists(string key) => Resolve(key) is { } path && File.Exists(path);

    private string? Resolve(string key)
    {
        if (string.IsNullOrWhiteSpace(key)
            || !(key.StartsWith($"{_pushCampaignFolder}/", StringComparison.Ordinal)
                || key.StartsWith($"{_bannerFolder}/", StringComparison.Ordinal)
                || key.StartsWith("push_campaigns/", StringComparison.Ordinal)
                || key.StartsWith("banners/", StringComparison.Ordinal))
            || key.Contains("..", StringComparison.Ordinal)
            || key.Contains('\\'))
        {
            return null;
        }

        string path = Path.GetFullPath(Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar)));
        return path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? path
            : null;
    }

    public async Task<Result<PushMediaSaveResult>> SaveBannerImageAsync(
        byte[] content,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        Result validation = PushMediaPolicy.Validate(PushMediaKind.Image, fileName, content);
        if (validation.IsFailure)
        {
            return Result.Failure<PushMediaSaveResult>(validation.Error);
        }

        string key = await WriteAsync(
            content,
            Path.GetExtension(fileName).ToLowerInvariant(),
            _bannerFolder,
            cancellationToken);
        return new PushMediaSaveResult(key, null, PushMediaKind.Image.ToString(), PushMediaPolicy.PublicAssetWarning);
    }

    private async Task<string> WriteAsync(
        byte[] bytes,
        string extension,
        string folder,
        CancellationToken cancellationToken)
    {
        string key = $"{folder}/{Guid.NewGuid():N}{extension}";
        string path = Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var output = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            81920,
            FileOptions.Asynchronous);
        await output.WriteAsync(bytes, cancellationToken);
        return key;
    }

    private static string ContentType(string extension) => extension.ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        ".gif" => "image/gif",
        ".mp4" => "video/mp4",
        ".webm" => "video/webm",
        _ => "application/octet-stream"
    };
}
