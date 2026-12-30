using OrderPro.Modules.Catalog.Domain.Products;
namespace OrderPro.Modules.Catalog.Domain.Brands;

public interface IBrandCommandRepository : IGenericCommandRepository<Brand, Guid>
{
    Task<Brand?> GetByNameAsync(string name, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Brand>> GetBySlugsForUpdateAsync(
        IReadOnlyCollection<string> slugs,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, Guid>> GetSlugOwnersAsync(
        IReadOnlyCollection<string> slugs,
        CancellationToken cancellationToken = default);

    Task<bool> IsSlugTakenAsync(string slug, Guid? excludeId, CancellationToken cancellationToken = default);
    void SetOriginalRowVersion(Brand brand, byte[] rowVersion);
}