using OrderPro.Modules.Catalog.Domain.Products;
namespace OrderPro.Modules.Catalog.Domain.Brands;

public interface IBrandRepository
{
    Task<Brand?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Brand?> GetByNameAsync(string name, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Brand>> GetBySlugsForUpdateAsync(
        IReadOnlyCollection<string> slugs,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, Guid>> GetSlugOwnersAsync(
        IReadOnlyCollection<string> slugs,
        CancellationToken cancellationToken = default);

    void Insert(Brand brand);
    void Delete(Brand brand);
    Task<bool> IsSlugTakenAsync(string slug, Guid? excludeId, CancellationToken cancellationToken = default);
    void SetOriginalRowVersion(Brand brand, byte[] rowVersion);
}