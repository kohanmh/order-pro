using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Infrastructure.Database;
using OrderPro.BuildingBlocks.Infrastructure.Data;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorProducts;

internal sealed class VendorProductRepository(CommandRepositoryContext<PricingDbContext> context) : GenericCommandRepository<VendorProduct, Guid, PricingDbContext>(context), IVendorProductCommandRepository
{

    public async Task<IReadOnlyList<VendorProduct>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await LoadAsync(x => ids.Contains(x.Id), cancellationToken);
    }

    public async Task<IReadOnlyList<VendorProduct>> GetByBranchProductPairsForUpdateAsync(
        IReadOnlyCollection<(Guid VendorBranchId, Guid ProductId)> pairs,
        CancellationToken cancellationToken = default)
    {
        if (pairs.Count == 0)
        {
            return [];
        }

        Guid[] branchIds = [.. pairs.Select(pair => pair.VendorBranchId).Distinct()];
        Guid[] productIds = [.. pairs.Select(pair => pair.ProductId).Distinct()];

        List<VendorProduct> candidates = await LoadAsync(x => branchIds.Contains(x.VendorBranchId) && productIds.Contains(x.ProductId), cancellationToken);

        HashSet<(Guid VendorBranchId, Guid ProductId)> wanted = [.. pairs];
        return [.. candidates.Where(x => wanted.Contains((x.VendorBranchId, x.ProductId)))];
    }

    public async Task<IReadOnlyDictionary<(Guid VendorBranchId, Guid ProductId), Guid>> GetPairOwnersAsync(
        IReadOnlyCollection<(Guid VendorBranchId, Guid ProductId)> pairs,
        CancellationToken cancellationToken = default)
    {
        if (pairs.Count == 0)
        {
            return new Dictionary<(Guid VendorBranchId, Guid ProductId), Guid>();
        }

        Guid[] branchIds = [.. pairs.Select(pair => pair.VendorBranchId).Distinct()];
        Guid[] productIds = [.. pairs.Select(pair => pair.ProductId).Distinct()];

        var rows = await ProjectAsync(x => branchIds.Contains(x.VendorBranchId) && productIds.Contains(x.ProductId), x => new { x.VendorBranchId, x.ProductId, x.Id }, cancellationToken);

        HashSet<(Guid VendorBranchId, Guid ProductId)> wanted = [.. pairs];
        return rows
            .Where(x => wanted.Contains((x.VendorBranchId, x.ProductId)))
            .GroupBy(x => (x.VendorBranchId, x.ProductId))
            .ToDictionary(g => g.Key, g => g.First().Id);
    }


    public async Task<IReadOnlySet<Guid>> GetExistingIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new HashSet<Guid>();
        }

        List<Guid> existing = await ProjectAsync(x => ids.Contains(x.Id), x => x.Id, cancellationToken);

        return existing.ToHashSet();
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id && x.IsActive, cancellationToken);

    public Task<bool> ExistsForBranchAndProductAsync(
        Guid vendorBranchId,
        Guid productId,
        Guid? excludeId,
        CancellationToken cancellationToken = default) =>
        ExistsAsync(
            x => x.VendorBranchId == vendorBranchId
                && x.ProductId == productId
                && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(VendorProduct vendorProduct, byte[] rowVersion) =>
        SetOriginalValue(vendorProduct, x => x.RowVersion, rowVersion);
}
