using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Customers;

internal sealed class CustomerAccessRepository(CustomersDbContext context) : ICustomerAccessRepository
{
    public Task<bool> IsMemberAsync(Guid userId, Guid customerId, CancellationToken cancellationToken = default) =>
        context.CustomerMemberships.AnyAsync(x => x.UserId == userId && x.CustomerId == customerId, cancellationToken);

    public async Task GrantMembershipAsync(Guid userId, Guid customerId, CancellationToken cancellationToken = default)
    {
        bool exists = await context.CustomerMemberships
            .AnyAsync(x => x.UserId == userId && x.CustomerId == customerId, cancellationToken);

        if (!exists)
        {
            context.CustomerMemberships.Add(CustomerMembership.Create(userId, customerId));
        }
    }

    public async Task GrantStoreAccessAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        bool exists = await context.StoreAccessGrants
            .AnyAsync(x => x.UserId == userId && x.StoreId == storeId, cancellationToken);

        if (!exists)
        {
            context.StoreAccessGrants.Add(StoreAccessGrant.Create(userId, customerId, storeId));
        }
    }

    public async Task<bool> RevokeMembershipAsync(Guid id, CancellationToken cancellationToken = default)
    {
        CustomerMembership? membership = await context.CustomerMemberships
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (membership is null)
        {
            return false;
        }

        context.CustomerMemberships.Remove(membership);
        return true;
    }

    public async Task<bool> RevokeStoreAccessAsync(Guid id, CancellationToken cancellationToken = default)
    {
        StoreAccessGrant? grant = await context.StoreAccessGrants
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (grant is null)
        {
            return false;
        }

        context.StoreAccessGrants.Remove(grant);
        return true;
    }

    public async Task<IReadOnlyList<Guid>> GetStoreGrantIdsAsync(
        Guid userId,
        Guid customerId,
        CancellationToken cancellationToken = default) =>
        await context.StoreAccessGrants
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.CustomerId == customerId)
            .Select(x => x.StoreId)
            .ToListAsync(cancellationToken);
}
