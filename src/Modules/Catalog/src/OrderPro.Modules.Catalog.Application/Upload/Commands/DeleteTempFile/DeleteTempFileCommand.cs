using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Upload.Commands.DeleteTempFile;

public sealed record DeleteTempFileCommand(string Path) : ICommand;
