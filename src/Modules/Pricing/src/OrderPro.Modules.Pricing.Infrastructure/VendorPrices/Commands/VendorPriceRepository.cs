using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Pricing.Infrastructure.Database;
using OrderPro.BuildingBlocks.Infrastructure.Data;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorPrices;

internal sealed class VendorPriceRepository(CommandRepositoryContext<PricingDbContext> context) : GenericCommandRepository<VendorPrice, Guid, PricingDbContext>(context), IVendorPriceCommandRepository
{

    public async Task<IReadOnlyList<VendorPrice>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await LoadAsync(x => ids.Contains(x.Id), cancellationToken);
    }


    public void SetOriginalRowVersion(VendorPrice vendorPrice, byte[] rowVersion) =>
        SetOriginalValue(vendorPrice, x => x.RowVersion, rowVersion);
}
