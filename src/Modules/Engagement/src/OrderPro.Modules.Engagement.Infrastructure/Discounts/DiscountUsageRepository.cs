using OrderPro.Modules.Engagement.Domain.DiscountUsages;
using OrderPro.Modules.Engagement.Domain.DiscountUsages.OrderItemDiscounts;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts;

internal sealed class DiscountUsageRepository(EngagementDbContext context) : IDiscountUsageRepository
{
    public async Task<DiscountUsage?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.DiscountUsages.FindAsync([id], cancellationToken);

    public async Task<IReadOnlyList<OrderItemDiscount>> GetLinesByUsageIdAsync(
        Guid usageId,
        CancellationToken cancellationToken = default) =>
        await context.OrderItemDiscounts
            .Where(x => x.DiscountUsageId == usageId)
            .ToListAsync(cancellationToken);

    public void Insert(DiscountUsage usage) => context.DiscountUsages.Add(usage);

    public void Insert(OrderItemDiscount line) => context.OrderItemDiscounts.Add(line);
}
