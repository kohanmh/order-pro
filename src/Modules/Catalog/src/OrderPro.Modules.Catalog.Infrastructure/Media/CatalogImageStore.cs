using OrderPro.Modules.Catalog.Application.Abstractions.Media;

namespace OrderPro.Modules.Catalog.Infrastructure.Media;

internal sealed class CatalogImageStore : ICatalogImageStore
{
    private readonly string _root;

    public CatalogImageStore(string root)
    {
        _root = Path.GetFullPath(root);
        Directory.CreateDirectory(Path.Combine(_root, "catalog"));
    }

    public async Task<string> SaveAsync(byte[] content, string extension, CancellationToken cancellationToken)
    {
        string name = $"{Guid.NewGuid():N}{extension}";
        string path = Path.Combine(_root, "catalog", name);
        await using var output = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            81920,
            FileOptions.Asynchronous);
        await output.WriteAsync(content, cancellationToken);
        return $"catalog/{name}";
    }

    public Stream? OpenRead(string fileName)
    {
        if (!IsSafeName(fileName))
        {
            return null;
        }

        string path = Path.GetFullPath(Path.Combine(_root, "catalog", fileName));
        string folder = Path.GetFullPath(Path.Combine(_root, "catalog")) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
        {
            return null;
        }

        return File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
    }

    private static bool IsSafeName(string fileName) =>
        fileName.Length is > 0 and <= 48
        && fileName.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' )
        && !fileName.Contains("..", StringComparison.Ordinal)
        && Path.GetFileName(fileName) == fileName;
}
