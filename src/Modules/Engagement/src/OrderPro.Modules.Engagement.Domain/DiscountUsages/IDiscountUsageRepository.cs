using OrderPro.Modules.Engagement.Domain.DiscountUsages.OrderItemDiscounts;
namespace OrderPro.Modules.Engagement.Domain.DiscountUsages;

public interface IDiscountUsageRepository
{
    Task<DiscountUsage?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OrderItemDiscount>> GetLinesByUsageIdAsync(
        Guid usageId,
        CancellationToken cancellationToken = default);

    void Insert(DiscountUsage usage);

    void Insert(OrderItemDiscount line);
}
