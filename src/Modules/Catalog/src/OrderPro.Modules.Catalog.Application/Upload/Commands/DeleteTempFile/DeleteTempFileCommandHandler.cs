using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Upload.Commands.DeleteTempFile;

internal sealed class DeleteTempFileCommandHandler(IStorageProvider storage)
    : ICommandHandler<DeleteTempFileCommand>
{
    public async Task<Result> Handle(DeleteTempFileCommand request, CancellationToken cancellationToken)
    {
        string path = (request.Path ?? string.Empty).Trim().Replace('\\', '/').Trim('/');
        string[] parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            return Result.Failure(ProductImageErrors.TempFileRequired);
        }

        string? sourceFolder = storage.ResolveFolder(parts[0]);
        string? tempFolder = storage.ResolveFolder(StorageFolderKeys.Temp);
        if (sourceFolder is null
            || tempFolder is null
            || !string.Equals(sourceFolder, tempFolder, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure(ProductImageErrors.TempFileRequired);
        }

        bool deleted = await storage.DeleteAsync(path, cancellationToken);
        return deleted ? Result.Success() : Result.Failure(ProductImageErrors.TempFileNotFound);
    }
}
