using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Media;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.UploadCatalogImage;

internal sealed class UploadCatalogImageCommandHandler(ICatalogImageStore imageStore)
    : ICommandHandler<UploadCatalogImageCommand, UploadCatalogImageResponse>
{
    public async Task<Result<UploadCatalogImageResponse>> Handle(
        UploadCatalogImageCommand request,
        CancellationToken cancellationToken)
    {
        Result validation = CatalogImagePolicy.Validate(request.Content);
        if (validation.IsFailure)
        {
            return Result.Failure<UploadCatalogImageResponse>(validation.Error);
        }

        string? extension = CatalogImagePolicy.DetectExtension(request.Content);
        if (extension is null)
        {
            return Result.Failure<UploadCatalogImageResponse>(ProductImageErrors.FileTypeNotAllowed);
        }

        string imagePath = await imageStore.SaveAsync(request.Content, extension, cancellationToken);
        return new UploadCatalogImageResponse(imagePath);
    }
}
