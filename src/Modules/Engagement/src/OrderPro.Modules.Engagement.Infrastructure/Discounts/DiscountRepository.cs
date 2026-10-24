using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts;

internal sealed class DiscountRepository(EngagementDbContext context) : IDiscountRepository
{
    public async Task<Discount?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Discounts.FindAsync([id], cancellationToken);

    public async Task<Discount?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        await WithTargets(context.Discounts)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Discount>> GetManyForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await WithTargets(context.Discounts)
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Discount>> GetRunningForUpdateAsync(
        DateTime now,
        CancellationToken cancellationToken = default) =>
        await WithTargets(context.Discounts)
            .Where(DiscountWindowPolicy.RunningAt(now))
            .OrderByDescending(x => x.Priority)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);

    public void Insert(Discount discount) => context.Discounts.Add(discount);

    public void Delete(Discount discount) => context.Discounts.Remove(discount);

    public Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.Discounts.AnyAsync(
            x => x.Code == code && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(Discount discount, byte[] rowVersion) =>
        context.Entry(discount).Property(x => x.RowVersion).OriginalValue = rowVersion;

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Discounts.AnyAsync(x => x.Id == id, cancellationToken);

    private static IQueryable<Discount> WithTargets(IQueryable<Discount> query) =>
        query
            .Include(x => x.Tiers)
            .Include(x => x.Products)
            .Include(x => x.CatalogCategories)
            .Include(x => x.Customers)
            .Include(x => x.CustomerCategories)
            .Include(x => x.StoreCategories)
            .Include(x => x.Vendors);
}
