using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Engagement.Domain.DiscountUsages;
using OrderPro.Modules.Engagement.Domain.DiscountUsages.OrderItemDiscounts;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts;

internal sealed class DiscountUsageCommandRepository(CommandRepositoryContext<EngagementDbContext> session)
    : GenericCommandRepository<DiscountUsage, Guid, EngagementDbContext>(session), IDiscountUsageCommandRepository
{
    public async Task<IReadOnlyList<OrderItemDiscount>> GetLinesByUsageIdAsync(Guid usageId, CancellationToken cancellationToken = default) =>
        await LoadRelatedAsync<OrderItemDiscount>(x => x.DiscountUsageId == usageId, cancellationToken);

    public void Add(OrderItemDiscount line) => AddRelated(line);
}