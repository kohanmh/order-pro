using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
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

    public async Task<IReadOnlyList<Guid>> GetCustomerIdsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await context.CustomerMemberships
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.CustomerId)
            .Select(x => x.CustomerId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetStoreIdsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await context.StoreAccessGrants
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.StoreId)
            .Select(x => x.StoreId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetStoreGrantIdsAsync(
        Guid userId,
        Guid customerId,
        CancellationToken cancellationToken = default) =>
        await context.StoreAccessGrants
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.CustomerId == customerId)
            .Select(x => x.StoreId)
            .ToListAsync(cancellationToken);

    public async Task ReplaceAsync(
        Guid userId,
        IReadOnlyList<Guid> customerIds,
        IReadOnlyList<StoreCustomerLink> stores,
        CancellationToken cancellationToken = default)
    {
        List<CustomerMembership> oldMemberships = await context.CustomerMemberships
            .Where(x => x.UserId == userId)
            .ToListAsync(cancellationToken);

        List<StoreAccessGrant> oldGrants = await context.StoreAccessGrants
            .Where(x => x.UserId == userId)
            .ToListAsync(cancellationToken);

        context.CustomerMemberships.RemoveRange(oldMemberships);
        context.StoreAccessGrants.RemoveRange(oldGrants);

        foreach (Guid customerId in customerIds)
        {
            context.CustomerMemberships.Add(CustomerMembership.Create(userId, customerId));
        }

        foreach (StoreCustomerLink store in stores)
        {
            context.StoreAccessGrants.Add(StoreAccessGrant.Create(userId, store.CustomerId, store.StoreId));
        }
    }
}
