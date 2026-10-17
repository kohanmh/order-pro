namespace OrderPro.Modules.Engagement.Domain.Discounts;

public interface IDiscountUsageRepository
{
    Task<DiscountUsage?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OrderItemDiscount>> GetLinesByUsageIdAsync(
        Guid usageId,
        CancellationToken cancellationToken = default);

    void Insert(DiscountUsage usage);

    void Insert(OrderItemDiscount line);
}
