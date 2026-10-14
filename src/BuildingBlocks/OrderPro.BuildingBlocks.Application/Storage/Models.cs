namespace OrderPro.BuildingBlocks.Application.Storage;

public sealed record FileUploadResult(Uri Url, string FileName, long Size, string RelativePath);

public sealed record FileDownloadResult(Stream Stream, string FileName, string ContentType, long Size);

public sealed record FileUrlResult(Uri Url, string FileName, string ContentType);
