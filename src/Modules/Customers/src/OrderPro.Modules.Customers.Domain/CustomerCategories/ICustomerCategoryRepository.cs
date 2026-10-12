namespace OrderPro.Modules.Customers.Domain.CustomerCategories;

public interface ICustomerCategoryRepository
{
    Task<CustomerCategory?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(CustomerCategory customerCategory);
    void Delete(CustomerCategory customerCategory);
    Task<bool> IsSlugUniqueAsync(Guid id, string slug, CancellationToken cancellationToken);
    Task<bool> AreAllActiveAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
    void SetOriginalRowVersion(CustomerCategory category, byte[] rowVersion);
}
