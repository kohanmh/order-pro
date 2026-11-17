using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Banners;

internal sealed class BannerRepository(EngagementDbContext context) : IBannerRepository
{
    public async Task<Banner?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Banners
            .Include(x => x.Customers)
            .Include(x => x.CustomerCategories)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Insert(Banner banner) => context.Banners.Add(banner);

    public void Delete(Banner banner) => context.Banners.Remove(banner);

    public void SetOriginalRowVersion(Banner banner, byte[] rowVersion) =>
        context.Entry(banner).Property(x => x.RowVersion).OriginalValue = rowVersion;

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Banners.AnyAsync(x => x.Id == id, cancellationToken);
}
