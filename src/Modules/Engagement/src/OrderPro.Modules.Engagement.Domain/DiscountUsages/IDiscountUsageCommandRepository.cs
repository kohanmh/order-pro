using OrderPro.Modules.Engagement.Domain.DiscountUsages.OrderItemDiscounts;
namespace OrderPro.Modules.Engagement.Domain.DiscountUsages;

public interface IDiscountUsageCommandRepository : IGenericCommandRepository<DiscountUsage, Guid>
{

    Task<IReadOnlyList<OrderItemDiscount>> GetLinesByUsageIdAsync(
        Guid usageId,
        CancellationToken cancellationToken = default);

    void Add(OrderItemDiscount line);
}
