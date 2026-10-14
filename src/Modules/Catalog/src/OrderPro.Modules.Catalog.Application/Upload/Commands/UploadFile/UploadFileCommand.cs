using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Upload.Commands.UploadFile;

public sealed record UploadFileCommand(
    byte[] Content,
    string FileName,
    string ContentType,
    string Group) : ICommand<UploadFileResponse>;

public sealed record UploadFileResponse(string FullPath, string VirtualPath);
