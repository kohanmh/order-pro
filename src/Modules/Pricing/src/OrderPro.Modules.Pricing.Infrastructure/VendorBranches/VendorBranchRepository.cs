using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorBranches.VendorBranchMethodRestrictions;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Infrastructure.Database;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorBranches;

internal sealed class VendorBranchRepository(PricingDbContext context) : IVendorBranchRepository
{
    public async Task<VendorBranch?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.VendorBranches.FindAsync([id], cancellationToken);

    public Task<VendorBranch?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.VendorBranches
            .Include(x => x.MethodRestrictions)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<VendorBranch>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await context.VendorBranches
            .AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }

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

    public async Task ReplaceMethodRestrictionsAsync(
        Guid branchId,
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds,
        CancellationToken cancellationToken = default)
    {
        List<VendorBranchMethodRestriction> current = await context.VendorBranchMethodRestrictions
            .Where(item => item.VendorBranchId == branchId)
            .ToListAsync(cancellationToken);

        HashSet<(BranchMethodKind Kind, Guid MethodId)> desired = [];
        foreach (Guid methodId in paymentMethodIds.Where(id => id != Guid.Empty).Distinct())
        {
            desired.Add((BranchMethodKind.Payment, methodId));
        }

        foreach (Guid methodId in deliveryMethodIds.Where(id => id != Guid.Empty).Distinct())
        {
            desired.Add((BranchMethodKind.Delivery, methodId));
        }

        var toRemove = current
            .Where(item => !desired.Contains((item.Kind, item.MethodId)))
            .ToList();
        context.VendorBranchMethodRestrictions.RemoveRange(toRemove);

        var existing = current
            .Select(item => (item.Kind, item.MethodId))
            .ToHashSet();

        foreach ((BranchMethodKind kind, Guid methodId) in desired)
        {
            if (!existing.Add((kind, methodId)))
            {
                continue;
            }

            Result<VendorBranchMethodRestriction> created =
                VendorBranchMethodRestriction.Create(branchId, kind, methodId);
            if (created.IsSuccess)
            {
                context.VendorBranchMethodRestrictions.Add(created.Value);
            }
        }
    }
}
