using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.Brands;

internal sealed class BrandRepository(CommandRepositoryContext<CatalogDbContext> session)
    : GenericCommandRepository<Brand, Guid, CatalogDbContext>(session), IBrandRepository
{
    public Task<Brand?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetByIdAsync(id, cancellationToken);

    public Task<Brand?> GetByNameAsync(string name, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<Brand>(x => x.Name == name, cancellationToken);

    public async Task<IReadOnlyList<Brand>> GetBySlugsForUpdateAsync(
        IReadOnlyCollection<string> slugs,
        CancellationToken cancellationToken = default)
    {
        if (slugs.Count == 0)
        {
            return [];
        }

        return await LoadAsync(x => slugs.Contains(x.Slug), cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, Guid>> GetSlugOwnersAsync(
        IReadOnlyCollection<string> slugs,
        CancellationToken cancellationToken = default)
    {
        if (slugs.Count == 0)
        {
            return new Dictionary<string, Guid>(StringComparer.Ordinal);
        }

        var rows = await ProjectAsync(x => slugs.Contains(x.Slug), x => new { x.Slug, x.Id }, cancellationToken);

        return rows.ToDictionary(x => x.Slug, x => x.Id, StringComparer.Ordinal);
    }

    public void Insert(Brand brand) => Add(brand);

    public Task<bool> IsSlugTakenAsync(string slug, Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(
            x => x.Slug == slug && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(Brand brand, byte[] rowVersion) =>
        SetOriginalValue(brand, x => x.RowVersion, rowVersion);
}