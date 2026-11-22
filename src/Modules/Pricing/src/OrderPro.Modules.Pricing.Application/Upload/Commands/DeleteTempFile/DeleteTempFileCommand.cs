namespace OrderPro.Modules.Pricing.Application.Upload.Commands.DeleteTempFile;

public sealed record DeleteTempFileCommand(string Path) : ICommand;
