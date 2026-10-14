using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application.Storage;

namespace OrderPro.BuildingBlocks.Infrastructure.Storage;

internal sealed class FileSystemStorageProvider(IOptions<StorageOptions> options) : IStorageProvider
{
    public Task<FileUploadResult> UploadAsync(
        string folder,
        Stream stream,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        _ = contentType;
        return UploadCoreAsync(folder, stream, fileName, subFolder: null, cancellationToken);
    }

    public Task<FileUploadResult> UploadAsync(
        string folder,
        Stream stream,
        string fileName,
        string contentType,
        string subFolder,
        CancellationToken cancellationToken = default)
    {
        _ = contentType;
        return UploadCoreAsync(folder, stream, fileName, subFolder, cancellationToken);
    }

    private async Task<FileUploadResult> UploadCoreAsync(
        string folder,
        Stream stream,
        string fileName,
        string? subFolder,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        string storedName = CreateStoredFileName(fileName);
        string folderName = NormalizeFolder(folder);
        string? nested = NormalizeSubFolder(subFolder);
        string path = ResolvePath(folder, storedName, nested);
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
        string relativePath = nested is null
            ? $"{folderName}/{storedName}"
            : $"{folderName}/{nested}/{storedName}";
        return new FileUploadResult(
            BuildUrl(folder, storedName, nested),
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
        string path = ResolvePath(folder, fileName, subFolder: null);
        if (!File.Exists(path))
        {
            return Task.FromResult<FileDownloadResult?>(null);
        }

        var info = new FileInfo(path);
#pragma warning disable CA2000 // caller owns the returned stream
        Stream stream = OpenReadStream(path);
#pragma warning restore CA2000
        return Task.FromResult<FileDownloadResult?>(
            new FileDownloadResult(stream, info.Name, ResolveContentType(info.Name, string.Empty), info.Length));
    }

    public Task<bool> DeleteAsync(
        string folder,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string path = ResolvePath(folder, fileName, subFolder: null);
        if (!File.Exists(path))
        {
            return Task.FromResult(false);
        }

        File.Delete(path);
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryResolveRelativeFile(relativePath, out string path) || !File.Exists(path))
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
        string path = ResolvePath(folder, fileName, subFolder: null);
        if (!File.Exists(path))
        {
            return Task.FromResult<FileUrlResult?>(null);
        }

        string name = Path.GetFileName(path);
        return Task.FromResult<FileUrlResult?>(
            new FileUrlResult(BuildUrl(folder, name, subFolder: null), name, ResolveContentType(name, string.Empty)));
    }

    public string? ResolveFolder(string folder) => options.Value.ResolveFolder(folder);

    public Task<bool> ExistsAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryResolveRelativeFile(relativePath, out string path))
        {
            return Task.FromResult(false);
        }

        return Task.FromResult(File.Exists(path));
    }

    public Task<string?> MoveAsync(
        string sourceRelativePath,
        string destinationFolder,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryResolveRelativeFile(sourceRelativePath, out string sourcePath) || !File.Exists(sourcePath))
        {
            return Task.FromResult<string?>(null);
        }

        string destFolder = NormalizeFolder(destinationFolder);
        string fileName = Path.GetFileName(sourcePath);
        string destinationPath = ResolvePath(destinationFolder, fileName, subFolder: null);
        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        if (File.Exists(destinationPath))
        {
            File.Delete(destinationPath);
        }

        File.Move(sourcePath, destinationPath);
        return Task.FromResult<string?>($"{destFolder}/{fileName}");
    }

    public string ToPublicPath(string? relativePath)
    {
        string path = (relativePath ?? string.Empty).Trim().Replace('\\', '/').Trim('/');
        if (path.Length == 0)
        {
            return string.Empty;
        }

        if (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return path;
        }

        string baseUrl = (options.Value.BaseUrl ?? string.Empty).Trim().TrimEnd('/');
        return string.IsNullOrWhiteSpace(baseUrl) ? path : CombineWithoutOverlap(baseUrl, path);
    }

    public string ToRelativePath(string? path)
    {
        string value = (path ?? string.Empty).Trim().Replace('\\', '/').Trim('/');
        if (value.Length == 0)
        {
            return string.Empty;
        }

        if (!value.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            && !value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri))
        {
            return value;
        }

        string baseUrl = (options.Value.BaseUrl ?? string.Empty).Trim().TrimEnd('/');
        if (!Uri.TryCreate(baseUrl + "/", UriKind.Absolute, out Uri? baseUri))
        {
            return uri.AbsolutePath.Trim('/');
        }

        string relative = uri.AbsolutePath.Trim('/');
        string prefix = baseUri.AbsolutePath.Trim('/');
        if (prefix.Length > 0 && relative.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            relative = relative[prefix.Length..].Trim('/');
        }

        return relative;
    }

    private static string CombineWithoutOverlap(string baseUrl, string relativePath)
    {
        if (!Uri.TryCreate(baseUrl + "/", UriKind.Absolute, out Uri? baseUri))
        {
            return $"{baseUrl}/{relativePath}";
        }

        string relative = relativePath;
        string[] baseParts = baseUri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (int start = 0; start < baseParts.Length; start++)
        {
            string suffix = string.Join('/', baseParts[start..]);
            if (relative.Equals(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return baseUrl;
            }

            if (relative.StartsWith(suffix + "/", StringComparison.OrdinalIgnoreCase))
            {
                relative = relative[(suffix.Length + 1)..];
                break;
            }
        }

        return relative.Length == 0 ? baseUrl : $"{baseUrl}/{relative}";
    }

    private string ResolvePath(string folder, string fileName, string? subFolder)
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
        string target = string.IsNullOrWhiteSpace(subFolder)
            ? Path.GetFullPath(Path.Combine(root, allowedFolder, safeName))
            : Path.GetFullPath(Path.Combine(root, allowedFolder, subFolder, safeName));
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

    private bool TryResolveRelativeFile(string relativePath, out string path)
    {
        path = string.Empty;
        string[] parts = (relativePath ?? string.Empty)
            .Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            return false;
        }

        string? folder = options.Value.ResolveFolder(parts[0]);
        if (folder is null)
        {
            return false;
        }

        try
        {
            string fileName = NormalizeFileName(parts[^1]);
            string[] nested = parts[1..^1];
            foreach (string segment in nested)
            {
                if (NormalizeSubFolder(segment) is null)
                {
                    return false;
                }
            }

            string root = GetRoot();
            string combined = Path.Combine([root, folder, .. nested, fileName]);
            string target = Path.GetFullPath(combined);
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            path = target;
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private string GetRoot()
    {
        StorageOptions storage = options.Value;
        if (string.IsNullOrWhiteSpace(storage.FolderPath))
        {
            throw new InvalidOperationException("Storage:FolderPath is not configured.");
        }

        return Path.GetFullPath(storage.FolderPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
    }

    private static string? NormalizeSubFolder(string? subFolder)
    {
        if (string.IsNullOrWhiteSpace(subFolder))
        {
            return null;
        }

        string name = subFolder.Trim();
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || name.Contains(Path.DirectorySeparatorChar)
            || name.Contains(Path.AltDirectorySeparatorChar)
            || name is "." or "..")
        {
            throw new ArgumentOutOfRangeException(nameof(subFolder), subFolder, "The storage subfolder is invalid.");
        }

        return name;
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

    private Uri BuildUrl(string folder, string fileName, string? subFolder)
    {
        string baseUrl = (options.Value.BaseUrl ?? string.Empty).Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new InvalidOperationException("Storage:BaseUrl is not configured.");
        }

        string allowedFolder = NormalizeFolder(folder);
        string nested = string.IsNullOrWhiteSpace(subFolder)
            ? string.Empty
            : $"/{Uri.EscapeDataString(subFolder)}";
        return new Uri(
            $"{baseUrl}/{Uri.EscapeDataString(allowedFolder)}{nested}/{Uri.EscapeDataString(fileName)}",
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
