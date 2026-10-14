using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application.Storage;

namespace OrderPro.BuildingBlocks.Infrastructure.Storage;

internal sealed class FileSystemStorageProvider(IOptions<StorageOptions> options) : IStorageProvider
{
    public async Task<FileUploadResult> UploadAsync(
        string folder,
        Stream stream,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        string storedName = CreateStoredFileName(fileName);
        string folderName = NormalizeFolder(folder);
        string path = ResolvePath(folder, storedName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var output = new FileStream(
            path,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.WriteThrough);
        await stream.CopyToAsync(output, cancellationToken);
        await output.FlushAsync(cancellationToken);
        string relativePath = $"{folderName}/{storedName}";
        return new FileUploadResult(
            BuildUrl(folder, storedName),
            storedName,
            output.Length,
            relativePath);
    }

    public Task<FileDownloadResult?> DownloadAsync(
        string folder,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string path = ResolvePath(folder, fileName);
        if (!File.Exists(path))
        {
            return Task.FromResult<FileDownloadResult?>(null);
        }

        var info = new FileInfo(path);
        Stream stream = OpenReadStream(path);
        return Task.FromResult<FileDownloadResult?>(
            new FileDownloadResult(stream, info.Name, ResolveContentType(info.Name, string.Empty), info.Length));
    }

    public Task<bool> DeleteAsync(
        string folder,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string path = ResolvePath(folder, fileName);
        if (!File.Exists(path))
        {
            return Task.FromResult(false);
        }

        File.Delete(path);
        return Task.FromResult(true);
    }

    public Task<FileUrlResult?> GetUrlAsync(
        string folder,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string path = ResolvePath(folder, fileName);
        if (!File.Exists(path))
        {
            return Task.FromResult<FileUrlResult?>(null);
        }

        string name = Path.GetFileName(path);
        return Task.FromResult<FileUrlResult?>(
            new FileUrlResult(BuildUrl(folder, name), name, ResolveContentType(name, string.Empty)));
    }

    private string ResolvePath(string folder, string fileName)
    {
        string allowedFolder = NormalizeFolder(folder);
        string safeName = NormalizeFileName(fileName);
        StorageOptions storage = options.Value;
        if (string.IsNullOrWhiteSpace(storage.FolderPath))
        {
            throw new InvalidOperationException("Storage:FolderPath is not configured.");
        }

        string root = Path.GetFullPath(storage.FolderPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(root);
        string target = Path.GetFullPath(Path.Combine(root, allowedFolder, safeName));
        if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The storage path is outside the configured root.");
        }

        return target;
    }

    private string NormalizeFolder(string folder)
    {
        string name = (folder ?? string.Empty).Trim();
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || name.Contains(Path.DirectorySeparatorChar)
            || name.Contains(Path.AltDirectorySeparatorChar)
            || name is "." or "..")
        {
            throw new ArgumentOutOfRangeException(nameof(folder), folder, "The storage folder is invalid.");
        }

        string? match = options.Value.ResolveFolder(name);
        if (match is null)
        {
            throw new ArgumentOutOfRangeException(nameof(folder), folder, "The storage folder is not allowed.");
        }

        return match;
    }

    private static string CreateStoredFileName(string fileName)
    {
        string extension = Path.GetExtension(NormalizeFileName(fileName));
        return $"{Guid.NewGuid():N}{extension}";
    }

    private static string NormalizeFileName(string fileName)
    {
        string name = Path.GetFileName((fileName ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(name) || name is "." or "..")
        {
            throw new ArgumentException("The file name is invalid.", nameof(fileName));
        }

        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(invalid, '_');
        }

        return name;
    }

    private Uri BuildUrl(string folder, string fileName)
    {
        string baseUrl = (options.Value.BaseUrl ?? string.Empty).Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new InvalidOperationException("Storage:BaseUrl is not configured.");
        }

        string allowedFolder = NormalizeFolder(folder);
        return new Uri(
            $"{baseUrl}/{Uri.EscapeDataString(allowedFolder)}/{Uri.EscapeDataString(fileName)}",
            UriKind.Absolute);
    }

    private static FileStream OpenReadStream(string path) =>
        new(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

    private static string ResolveContentType(string fileName, string contentType)
    {
        if (!string.IsNullOrWhiteSpace(contentType))
        {
            return contentType;
        }

        return Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".svg" => "image/svg+xml",
            ".pdf" => "application/pdf",
            _ => "application/octet-stream"
        };
    }
}
