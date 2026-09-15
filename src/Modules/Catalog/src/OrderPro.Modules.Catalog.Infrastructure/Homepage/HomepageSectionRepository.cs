using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Catalog.Domain.Homepage;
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

    public void SetOriginalRowVersion(HomepageSection section, byte[] rowVersion) =>
        context.Entry(section).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
