using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Pricing.Infrastructure.Database;

namespace OrderPro.Modules.Pricing.Infrastructure.Vendors;

internal sealed class VendorBranchRepository(PricingDbContext context) : IVendorBranchRepository
{
    public async Task<VendorBranch?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.VendorBranches.FindAsync([id], cancellationToken);

    public Task<VendorBranch?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.VendorBranches
            .Include(x => x.MethodRestrictions)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Insert(VendorBranch branch) => context.VendorBranches.Add(branch);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.VendorBranches.AnyAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.VendorBranches.AnyAsync(x => x.Id == id && x.IsActive, cancellationToken);

    public Task<bool> IsCodeTakenAsync(
        Guid vendorId,
        string code,
        Guid? excludeId,
        CancellationToken cancellationToken = default) =>
        context.VendorBranches.AnyAsync(
            x => x.VendorId == vendorId && x.Code == code && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(VendorBranch branch, byte[] rowVersion) =>
        context.Entry(branch).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
