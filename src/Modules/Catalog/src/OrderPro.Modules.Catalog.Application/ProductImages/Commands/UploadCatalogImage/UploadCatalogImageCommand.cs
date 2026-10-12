using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.UploadCatalogImage;

public sealed record UploadCatalogImageCommand(byte[] Content) : ICommand<UploadCatalogImageResponse>;

public sealed record UploadCatalogImageResponse(string ImagePath);
