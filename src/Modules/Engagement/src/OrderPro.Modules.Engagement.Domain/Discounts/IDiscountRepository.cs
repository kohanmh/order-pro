namespace OrderPro.Modules.Engagement.Domain.Discounts;

public interface IDiscountRepository
{
    Task<Discount?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(Discount discount);
    void Delete(Discount discount);
}