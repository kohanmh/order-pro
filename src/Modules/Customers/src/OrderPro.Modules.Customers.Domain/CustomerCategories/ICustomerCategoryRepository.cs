using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.CustomerCategories;

public interface ICustomerCategoryRepository : ICommandRepository<CustomerCategory, Guid>
{
    Task<bool> IsSlugUniqueAsync(Guid id, string slug, CancellationToken cancellationToken);
    Task<bool> AreAllActiveAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
    void SetOriginalRowVersion(CustomerCategory category, byte[] rowVersion);
}
