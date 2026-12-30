using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.CustomerCategories.Commands;

internal sealed class CustomerCategoryCommandRepository(CommandRepositoryContext<CustomersDbContext> context) : GenericCommandRepository<CustomerCategory, Guid, CustomersDbContext>(context), ICustomerCategoryCommandRepository
{

    public async Task<bool> IsSlugUniqueAsync(Guid id, string slug, CancellationToken cancellationToken)
    {
        string normalized = slug.Trim().ToLowerInvariant();
        return !await ExistsAsync(c => (id == Guid.Empty || c.Id != id) && c.Slug == normalized, cancellationToken);
    }

    public async Task<bool> AreAllActiveAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return true;
        }

        int count = await CountAsync(x => x.IsActive && ids.Contains(x.Id), cancellationToken);

        return count == ids.Count;
    }

    public void SetOriginalRowVersion(CustomerCategory category, byte[] rowVersion) =>
        SetOriginalValue(category, x => x.RowVersion, rowVersion);
}

