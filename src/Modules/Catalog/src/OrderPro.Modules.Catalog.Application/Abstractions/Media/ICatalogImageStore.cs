namespace OrderPro.Modules.Catalog.Application.Abstractions.Media;

public interface ICatalogImageStore
{
    Task<string> SaveAsync(byte[] content, string extension, CancellationToken cancellationToken);

    Stream? OpenRead(string fileName);
}
