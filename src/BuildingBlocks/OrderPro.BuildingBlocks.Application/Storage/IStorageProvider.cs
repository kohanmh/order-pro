namespace OrderPro.BuildingBlocks.Application.Storage;

public interface IStorageProvider
{
    Task<FileUploadResult> UploadAsync(
        string folder,
        Stream stream,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<FileUploadResult> UploadAsync(
        string folder,
        Stream stream,
        string fileName,
        string contentType,
        string subFolder,
        CancellationToken cancellationToken = default);

    Task<FileDownloadResult?> DownloadAsync(
        string folder,
        string fileName,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        string folder,
        string fileName,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(string relativePath, CancellationToken cancellationToken = default);

    Task<FileUrlResult?> GetUrlAsync(
        string folder,
        string fileName,
        CancellationToken cancellationToken = default);

    string? ResolveFolder(string folder);

    Task<bool> ExistsAsync(string relativePath, CancellationToken cancellationToken = default);

    Task<string?> MoveAsync(
        string sourceRelativePath,
        string destinationFolder,
        CancellationToken cancellationToken = default);

    string ToPublicPath(string? relativePath);

    string ToRelativePath(string? path);
}
