using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Pricing.Infrastructure.Database;


namespace OrderPro.Modules.Pricing.Infrastructure.Vendors;

internal sealed class VendorRepository(PricingDbContext context) : IVendorRepository
{
    public async Task<Vendor?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Vendors.FindAsync([id], cancellationToken);

    public void Insert(Vendor vendor) => context.Vendors.Add(vendor);

    public void Delete(Vendor vendor) => context.Vendors.Remove(vendor);
}