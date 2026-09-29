namespace OrderPro.Modules.Customers.Domain.StoreCategories;

public interface IStoreCategoryRepository
{
    void Insert(StoreCategory category);
    Task<StoreCategory?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> IsNameUniqueAsync(string name, Guid excludeId, CancellationToken cancellationToken);
    Task<bool> HasDefaultCategoryAsync(Guid excludeId, CancellationToken cancellationToken);
    void Delete(StoreCategory storeCategory);
    Task<bool> ExistAllAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
    Task ReplaceMethodRestrictionsAsync(
        Guid categoryId,
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds,
        CancellationToken cancellationToken);
}