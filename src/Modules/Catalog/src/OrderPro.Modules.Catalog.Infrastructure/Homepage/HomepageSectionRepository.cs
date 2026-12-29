using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageAudienceRestrictions;
using OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageSectionProducts;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.Homepage;

internal sealed class HomepageSectionRepository(CommandRepositoryContext<CatalogDbContext> session, CatalogDbContext context)
    : GenericCommandRepository<HomepageSection, Guid, CatalogDbContext>(session), IHomepageSectionRepository
{
    public Task<HomepageSection?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetByIdAsync(id, cancellationToken);

    public Task<HomepageSection?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.HomepageSections
            .Include(x => x.Products)
            .Include(x => x.AudienceRestrictions)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Insert(HomepageSection section) => Add(section);

    void IHomepageSectionRepository.Delete(HomepageSection section)
    {
        RemoveRelatedRange(section.Products);
        RemoveRelatedRange(section.AudienceRestrictions);
        Delete(section);
    }

    public void SetOriginalRowVersion(HomepageSection section, byte[] rowVersion) =>
        SetOriginalValue(section, x => x.RowVersion, rowVersion);

    public async Task ReplaceProductsAsync(
        Guid sectionId,
        IReadOnlyList<(Guid ProductId, int SortOrder)> products,
        CancellationToken cancellationToken = default)
    {
        List<HomepageSectionProduct> current = await LoadRelatedAsync<HomepageSectionProduct>(item => item.SectionId == sectionId, cancellationToken);

        List<(Guid ProductId, int SortOrder)> desired = [.. products.Where(item => item.ProductId != Guid.Empty)];
        HashSet<Guid> desiredIds = [.. desired.Select(item => item.ProductId)];
        List<HomepageSectionProduct> toRemove = [.. current.Where(item => !desiredIds.Contains(item.ProductId))];
        RemoveRelatedRange(toRemove);

        var existing = current
            .Where(item => desiredIds.Contains(item.ProductId))
            .ToDictionary(item => item.ProductId);

        foreach ((Guid productId, int sortOrder) in desired)
        {
            if (existing.TryGetValue(productId, out HomepageSectionProduct? link))
            {
                if (link.SortOrder != sortOrder)
                {
                    link.SetSortOrder(sortOrder);
                }

                continue;
            }

            var created = HomepageSectionProduct.Create(sectionId, productId, sortOrder);
            AddRelated(created);
            existing[productId] = created;
        }
    }

    public async Task ReplaceAudienceRestrictionsAsync(
        Guid sectionId,
        IReadOnlyList<Guid> customerIds,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        CancellationToken cancellationToken = default)
    {
        List<HomepageAudienceRestriction> current = await LoadRelatedAsync<HomepageAudienceRestriction>(item => item.SectionId == sectionId, cancellationToken);

        HashSet<(HomepageAudienceKind Kind, Guid AudienceId)> desired = [];
        foreach (Guid audienceId in customerIds.Where(id => id != Guid.Empty).Distinct())
        {
            desired.Add((HomepageAudienceKind.Customer, audienceId));
        }

        foreach (Guid audienceId in customerCategoryIds.Where(id => id != Guid.Empty).Distinct())
        {
            desired.Add((HomepageAudienceKind.CustomerCategory, audienceId));
        }

        foreach (Guid audienceId in storeCategoryIds.Where(id => id != Guid.Empty).Distinct())
        {
            desired.Add((HomepageAudienceKind.StoreCategory, audienceId));
        }

        List<HomepageAudienceRestriction> toRemove =
            [.. current.Where(item => !desired.Contains((item.Kind, item.AudienceId)))];
        RemoveRelatedRange(toRemove);

        var existing = current.Select(item => (item.Kind, item.AudienceId)).ToHashSet();
        foreach ((HomepageAudienceKind kind, Guid audienceId) in desired)
        {
            if (!existing.Add((kind, audienceId)))
            {
                continue;
            }

            AddRelated(
                HomepageAudienceRestriction.Create(sectionId, kind, audienceId));
        }
    }
}
