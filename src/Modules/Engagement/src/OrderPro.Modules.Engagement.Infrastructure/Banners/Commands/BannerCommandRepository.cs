using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Domain.Banners.BannerCustomerCategories;
using OrderPro.Modules.Engagement.Domain.Banners.BannerCustomers;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Banners;

internal sealed class BannerCommandRepository(CommandRepositoryContext<EngagementDbContext> session)
    : GenericCommandRepository<Banner, Guid, EngagementDbContext>(session), IBannerCommandRepository
{
    public override Task<Banner?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        LoadSingleWithAsync(x => x.Id == id, cancellationToken, x => x.Customers, x => x.CustomerCategories);

    public void SetOriginalRowVersion(Banner banner, byte[] rowVersion) =>
        SetOriginalValue(banner, x => x.RowVersion, rowVersion);

    public Result ReplaceAudience(Banner banner, IReadOnlyList<Guid> customerIds, IReadOnlyList<Guid> customerCategoryIds)
    {
        var desiredCustomers = customerIds.Where(id => id != Guid.Empty).Distinct().ToHashSet();
        var desiredCategories = customerCategoryIds.Where(id => id != Guid.Empty).Distinct().ToHashSet();
        foreach (BannerCustomer item in banner.Customers.Where(x => !desiredCustomers.Contains(x.CustomerId)).ToList())
        {
            RemoveRelated(item);
        }
        foreach (BannerCustomerCategory item in banner.CustomerCategories.Where(x => !desiredCategories.Contains(x.CustomerCategoryId)).ToList())
        {
            RemoveRelated(item);
        }

        Result replaced = banner.ReplaceAudience(customerIds, customerCategoryIds);
        if (replaced.IsFailure)
        {
            return replaced;
        }

        foreach (BannerCustomer item in banner.Customers)
        {
            if (!IsTracked(item))
            {
                AddRelated(item);
            }
        }
        foreach (BannerCustomerCategory item in banner.CustomerCategories)
        {
            if (!IsTracked(item))
            {
                AddRelated(item);
            }
        }
        return Result.Success();
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id, cancellationToken);
}