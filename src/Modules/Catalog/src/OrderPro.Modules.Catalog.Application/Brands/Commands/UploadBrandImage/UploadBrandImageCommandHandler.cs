using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.UploadBrandImage;

internal sealed class UploadBrandImageCommandHandler(IStorageProvider storage)
    : ICommandHandler<UploadBrandImageCommand, UploadBrandImageResponse>
{
    private const string Folder = StorageFolderKeys.Brand;

    public async Task<Result<UploadBrandImageResponse>> Handle(
        UploadBrandImageCommand request,
        CancellationToken cancellationToken)
    {
        Result validation = CatalogImagePolicy.Validate(request.Content);
        if (validation.IsFailure)
        {
            return Result.Failure<UploadBrandImageResponse>(validation.Error);
        }

        string extension = CatalogImagePolicy.DetectExtension(request.Content)!;
        string fileName = Path.GetFileName(request.FileName.Trim());
        if (string.IsNullOrWhiteSpace(Path.GetExtension(fileName)))
        {
            fileName += extension;
        }

        await using var stream = new MemoryStream(request.Content, writable: false);
        FileUploadResult uploaded = await storage.UploadAsync(
            Folder,
            stream,
            fileName,
            string.IsNullOrWhiteSpace(request.ContentType) ? "application/octet-stream" : request.ContentType,
            cancellationToken);

        return new UploadBrandImageResponse(uploaded.Url, uploaded.FileName, uploaded.Size);
    }
}
