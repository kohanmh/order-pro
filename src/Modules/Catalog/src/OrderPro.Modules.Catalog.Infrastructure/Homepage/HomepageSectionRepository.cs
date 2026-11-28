using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageAudienceRestrictions;
using OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageSectionProducts;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.Homepage;

internal sealed class HomepageSectionRepository(CatalogDbContext context) : IHomepageSectionRepository
{
    public async Task<HomepageSection?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.HomepageSections.FindAsync([id], cancellationToken);

    public Task<HomepageSection?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.HomepageSections
            .Include(x => x.Products)
            .Include(x => x.AudienceRestrictions)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Insert(HomepageSection section) => context.HomepageSections.Add(section);

    public void Delete(HomepageSection section)
    {
        context.HomepageSectionProducts.RemoveRange(section.Products);
        context.HomepageAudienceRestrictions.RemoveRange(section.AudienceRestrictions);
        context.HomepageSections.Remove(section);
    }

    public void SetOriginalRowVersion(HomepageSection section, byte[] rowVersion) =>
        context.Entry(section).Property(x => x.RowVersion).OriginalValue = rowVersion;

    public async Task ReplaceProductsAsync(
        Guid sectionId,
        IReadOnlyList<(Guid ProductId, int SortOrder)> products,
        CancellationToken cancellationToken = default)
    {
        List<HomepageSectionProduct> current = await context.HomepageSectionProducts
            .Where(item => item.SectionId == sectionId)
            .ToListAsync(cancellationToken);

        List<(Guid ProductId, int SortOrder)> desired = [.. products.Where(item => item.ProductId != Guid.Empty)];
        HashSet<Guid> desiredIds = [.. desired.Select(item => item.ProductId)];
        List<HomepageSectionProduct> toRemove = [.. current.Where(item => !desiredIds.Contains(item.ProductId))];
        context.HomepageSectionProducts.RemoveRange(toRemove);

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
            context.HomepageSectionProducts.Add(created);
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
        List<HomepageAudienceRestriction> current = await context.HomepageAudienceRestrictions
            .Where(item => item.SectionId == sectionId)
            .ToListAsync(cancellationToken);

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
        context.HomepageAudienceRestrictions.RemoveRange(toRemove);

        var existing = current.Select(item => (item.Kind, item.AudienceId)).ToHashSet();
        foreach ((HomepageAudienceKind kind, Guid audienceId) in desired)
        {
            if (!existing.Add((kind, audienceId)))
            {
                continue;
            }

            context.HomepageAudienceRestrictions.Add(
                HomepageAudienceRestriction.Create(sectionId, kind, audienceId));
        }
    }
}
