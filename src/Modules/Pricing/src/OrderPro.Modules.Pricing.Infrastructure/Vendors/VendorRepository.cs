using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Pricing.Infrastructure.Database;

namespace OrderPro.Modules.Pricing.Infrastructure.Vendors;

internal sealed class VendorRepository(PricingDbContext context) : IVendorRepository
{
    public async Task<Vendor?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Vendors.FindAsync([id], cancellationToken);

    public void Insert(Vendor vendor) => context.Vendors.Add(vendor);

    public void Delete(Vendor vendor) => context.Vendors.Remove(vendor);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Vendors.AnyAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Vendors.AnyAsync(x => x.Id == id && x.IsActive, cancellationToken);

    public Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.Vendors.AnyAsync(
            x => x.Code == code && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(Vendor vendor, byte[] rowVersion) =>
        context.Entry(vendor).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
