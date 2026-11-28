using OrderPro.Modules.Pricing.Domain.VendorProducts;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Pricing.Infrastructure.Database;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorProducts;

internal sealed class VendorProductRepository(PricingDbContext context) : IVendorProductRepository
{
    public async Task<VendorProduct?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.VendorProducts.FindAsync([id], cancellationToken);

    public async Task<IReadOnlyList<VendorProduct>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await context.VendorProducts
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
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

        List<VendorProduct> candidates = await context.VendorProducts
            .Where(x => branchIds.Contains(x.VendorBranchId) && productIds.Contains(x.ProductId))
            .ToListAsync(cancellationToken);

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

        var rows = await context.VendorProducts
            .AsNoTracking()
            .Where(x => branchIds.Contains(x.VendorBranchId) && productIds.Contains(x.ProductId))
            .Select(x => new { x.VendorBranchId, x.ProductId, x.Id })
            .ToListAsync(cancellationToken);

        HashSet<(Guid VendorBranchId, Guid ProductId)> wanted = [.. pairs];
        return rows
            .Where(x => wanted.Contains((x.VendorBranchId, x.ProductId)))
            .GroupBy(x => (x.VendorBranchId, x.ProductId))
            .ToDictionary(g => g.Key, g => g.First().Id);
    }

    public void Insert(VendorProduct vendorProduct) => context.VendorProducts.Add(vendorProduct);

    public async Task<IReadOnlySet<Guid>> GetExistingIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new HashSet<Guid>();
        }

        List<Guid> existing = await context.VendorProducts
            .AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        return existing.ToHashSet();
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.VendorProducts.AnyAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.VendorProducts.AnyAsync(x => x.Id == id && x.IsActive, cancellationToken);

    public Task<bool> ExistsForBranchAndProductAsync(
        Guid vendorBranchId,
        Guid productId,
        Guid? excludeId,
        CancellationToken cancellationToken = default) =>
        context.VendorProducts.AnyAsync(
            x => x.VendorBranchId == vendorBranchId
                && x.ProductId == productId
                && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(VendorProduct vendorProduct, byte[] rowVersion) =>
        context.Entry(vendorProduct).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
