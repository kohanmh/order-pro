using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorBranches.VendorBranchMethodRestrictions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Infrastructure.Database;
using OrderPro.BuildingBlocks.Infrastructure.Data;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorBranches;

internal sealed class VendorBranchRepository(CommandRepositoryContext<PricingDbContext> context) : GenericCommandRepository<VendorBranch, Guid, PricingDbContext>(context), IVendorBranchCommandRepository
{

    public Task<VendorBranch?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        LoadWithAsync(x => x.Id == id, x => x.MethodRestrictions, cancellationToken);

    public async Task<IReadOnlyList<VendorBranch>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await LoadRelatedAsync<VendorBranch>(x => ids.Contains(x.Id), cancellationToken, tracked: false);
    }


    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id && x.IsActive, cancellationToken);

    public Task<bool> IsCodeTakenAsync(
        Guid vendorId,
        string code,
        Guid? excludeId,
        CancellationToken cancellationToken = default) =>
        ExistsAsync(
            x => x.VendorId == vendorId && x.Code == code && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(VendorBranch branch, byte[] rowVersion) =>
        SetOriginalValue(branch, x => x.RowVersion, rowVersion);

    public async Task ReplaceMethodRestrictionsAsync(
        Guid branchId,
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds,
        CancellationToken cancellationToken = default)
    {
        List<VendorBranchMethodRestriction> current = await LoadRelatedAsync<VendorBranchMethodRestriction>(item => item.VendorBranchId == branchId, cancellationToken);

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
        RemoveRelatedRange(toRemove);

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
                AddRelated(created.Value);
            }
        }
    }
}
