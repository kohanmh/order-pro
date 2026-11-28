using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Domain.Banners.BannerCustomerCategories;
using OrderPro.Modules.Engagement.Domain.Banners.BannerCustomers;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;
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

    public Result ReplaceAudience(
        Banner banner,
        IReadOnlyList<Guid> customerIds,
        IReadOnlyList<Guid> customerCategoryIds)
    {
        var desiredCustomers = customerIds.Where(id => id != Guid.Empty).Distinct().ToHashSet();
        var desiredCategories = customerCategoryIds.Where(id => id != Guid.Empty).Distinct().ToHashSet();

        foreach (BannerCustomer item in banner.Customers
            .Where(x => !desiredCustomers.Contains(x.CustomerId))
            .ToList())
        {
            context.BannerCustomers.Remove(item);
        }

        foreach (BannerCustomerCategory item in banner.CustomerCategories
            .Where(x => !desiredCategories.Contains(x.CustomerCategoryId))
            .ToList())
        {
            context.BannerCustomerCategories.Remove(item);
        }

        Result replaced = banner.ReplaceAudience(customerIds, customerCategoryIds);
        if (replaced.IsFailure)
        {
            return replaced;
        }

        foreach (BannerCustomer item in banner.Customers)
        {
            if (context.Entry(item).State == EntityState.Detached)
            {
                context.BannerCustomers.Add(item);
            }
        }

        foreach (BannerCustomerCategory item in banner.CustomerCategories)
        {
            if (context.Entry(item).State == EntityState.Detached)
            {
                context.BannerCustomerCategories.Add(item);
            }
        }

        return Result.Success();
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Banners.AnyAsync(x => x.Id == id, cancellationToken);
}
