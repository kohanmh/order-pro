using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Commands;

internal sealed class CustomerAccessCommandRepository(CustomersDbContext context) : GenericCommandRepository<CustomerMembership, Guid, CustomersDbContext>(context), ICustomerAccessCommandRepository
{
    public Task<bool> IsMemberAsync(Guid userId, Guid customerId, CancellationToken cancellationToken = default) =>
        Entities.AnyAsync(x => x.UserId == userId && x.CustomerId == customerId, cancellationToken);

    public async Task GrantMembershipAsync(Guid userId, Guid customerId, CancellationToken cancellationToken = default)
    {
        bool exists = await Entities
            .AnyAsync(x => x.UserId == userId && x.CustomerId == customerId, cancellationToken);

        if (!exists)
        {
            Add(CustomerMembership.Create(userId, customerId));
        }
    }

    public async Task GrantStoreAccessAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        bool exists = await Set<StoreAccessGrant>()
            .AnyAsync(x => x.UserId == userId && x.StoreId == storeId, cancellationToken);

        if (!exists)
        {
            Set<StoreAccessGrant>().Add(StoreAccessGrant.Create(userId, customerId, storeId));
        }
    }

    public async Task<bool> RevokeMembershipAsync(Guid id, CancellationToken cancellationToken = default)
    {
        CustomerMembership? membership = await Entities
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (membership is null)
        {
            return false;
        }

        Delete(membership);
        return true;
    }

    public async Task<bool> RevokeStoreAccessAsync(Guid id, CancellationToken cancellationToken = default)
    {
        StoreAccessGrant? grant = await Set<StoreAccessGrant>()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (grant is null)
        {
            return false;
        }

        Set<StoreAccessGrant>().Remove(grant);
        return true;
    }

    public async Task<IReadOnlyList<Guid>> GetStoreGrantIdsAsync(
        Guid userId,
        Guid customerId,
        CancellationToken cancellationToken = default) =>
        await Set<StoreAccessGrant>()
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.CustomerId == customerId)
            .Select(x => x.StoreId)
            .ToListAsync(cancellationToken);
}
