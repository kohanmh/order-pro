using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.StoreCategories;

public interface IStoreCategoryCommandRepository : IGenericCommandRepository<StoreCategory, Guid>
{
    Task<bool> IsNameUniqueAsync(string name, Guid excludeId, CancellationToken cancellationToken);
    Task<bool> HasDefaultCategoryAsync(Guid excludeId, CancellationToken cancellationToken);
    Task<bool> ExistAllAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
    Task ReplaceMethodRestrictionsAsync(
        Guid categoryId,
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds,
        CancellationToken cancellationToken);
}
