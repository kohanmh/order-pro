using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Pricing.Infrastructure.Database;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorPrices;

internal sealed class VendorPriceRepository(PricingDbContext context) : IVendorPriceRepository
{
    public async Task<VendorPrice?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.VendorPrices.FindAsync([id], cancellationToken);

    public void Insert(VendorPrice vendorPrice) => context.VendorPrices.Add(vendorPrice);

    public void SetOriginalRowVersion(VendorPrice vendorPrice, byte[] rowVersion) =>
        context.Entry(vendorPrice).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
