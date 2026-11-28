using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Upload.Commands.UploadFile;

internal sealed class UploadFileCommandHandler(IStorageProvider storage)
    : ICommandHandler<UploadFileCommand, UploadFileResponse>
{
    public async Task<Result<UploadFileResponse>> Handle(
        UploadFileCommand request,
        CancellationToken cancellationToken)
    {
        string group = Path.GetFileName((request.Group ?? string.Empty).Trim());
        string? groupFolder = storage.ResolveFolder(group);
        string? tempFolder = storage.ResolveFolder(StorageFolderKeys.Temp);
        if (string.IsNullOrWhiteSpace(group)
            || groupFolder is null
            || tempFolder is null
            || string.Equals(groupFolder, tempFolder, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<UploadFileResponse>(ProductImageErrors.InvalidUploadGroup);
        }

        Result validation = CatalogImagePolicy.Validate(request.Content);
        if (validation.IsFailure)
        {
            return Result.Failure<UploadFileResponse>(validation.Error);
        }

        string extension = CatalogImagePolicy.DetectExtension(request.Content)!;
        string fileName = Path.GetFileName((request.FileName ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = $"file{extension}";
        }
        else if (string.IsNullOrWhiteSpace(Path.GetExtension(fileName)))
        {
            fileName += extension;
        }

        await using var stream = new MemoryStream(request.Content, writable: false);
        FileUploadResult uploaded = await storage.UploadAsync(
            StorageFolderKeys.Temp,
            stream,
            fileName,
            string.IsNullOrWhiteSpace(request.ContentType) ? "application/octet-stream" : request.ContentType,
            groupFolder,
            cancellationToken);

        return new UploadFileResponse(
            storage.ToPublicPath(uploaded.RelativePath),
            uploaded.RelativePath);
    }
}
