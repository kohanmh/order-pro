using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.UploadBrandImage;

public sealed record UploadBrandImageCommand(
    byte[] Content,
    string FileName,
    string ContentType) : ICommand<UploadBrandImageResponse>;

public sealed record UploadBrandImageResponse(Uri Url, string FileName, long Size);
