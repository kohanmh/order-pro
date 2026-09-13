using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts;

internal sealed class DiscountRepository(EngagementDbContext context) : IDiscountRepository
{
    public async Task<Discount?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Discounts.FindAsync([id], cancellationToken);

    public void Insert(Discount discount) => context.Discounts.Add(discount);

    public void Delete(Discount discount) => context.Discounts.Remove(discount);
}