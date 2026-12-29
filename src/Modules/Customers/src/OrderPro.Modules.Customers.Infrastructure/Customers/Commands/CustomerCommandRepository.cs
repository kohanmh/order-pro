using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Commands;

internal sealed class CustomerCommandRepository(CommandRepositoryContext<CustomersDbContext> context) : GenericCommandRepository<Customer, Guid, CustomersDbContext>(context), ICustomerCommandRepository
{
    public async Task<IReadOnlyList<Customer>> FindForRegistrationAsync(string nationalCode, CancellationToken cancellationToken) =>
        await LoadWithAsync(customer => customer.NationalCode == nationalCode, customer => customer.Memberships, customer => customer.Id, 2, cancellationToken);

    public async Task<Customer?> GetWithCreditAsync(Guid id, CancellationToken cancellationToken = default) =>
        await LoadWithAsync(x => x.Id == id, x => x.CreditLedgers, cancellationToken);

    public async Task<Customer?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        await LoadWithAsync(x => x.Id == id, x => x.Stores, cancellationToken);

    public async Task LoadStoresForArchiveAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken cancellationToken = default)
    {
        if (customerIds.Count > 0)
        {
            // EF relationship fixup populates Stores on the customers already tracked by the chunk.
            await LoadRelatedAsync<Store>(store => customerIds.Contains(store.CustomerId), cancellationToken);
        }
    }

    public async Task<IReadOnlyList<Customer>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await LoadAsync(x => ids.Contains(x.Id), cancellationToken);
    }

    public async Task<IReadOnlyList<Customer>> GetByCodesForUpdateAsync(
        IReadOnlyCollection<string> codes,
        CancellationToken cancellationToken = default)
    {
        if (codes.Count == 0)
        {
            return [];
        }

        return await LoadAsync(x => codes.Contains(x.Code), cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, Guid>> GetCodeOwnersAsync(
        IReadOnlyCollection<string> codes,
        CancellationToken cancellationToken = default)
    {
        if (codes.Count == 0)
        {
            return new Dictionary<string, Guid>(StringComparer.Ordinal);
        }

        var rows = await ProjectAsync(x => codes.Contains(x.Code), x => new { x.Code, x.Id }, cancellationToken);

        return rows.ToDictionary(x => x.Code, x => x.Id, StringComparer.Ordinal);
    }

    public async Task<IReadOnlySet<Guid>> GetExistingIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new HashSet<Guid>();
        }

        List<Guid> existing = await ProjectAsync(x => ids.Contains(x.Id) && !x.IsDeleted, x => x.Id, cancellationToken);

        return existing.ToHashSet();
    }

    public Task<bool> ExistsUndeletedAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(customer => customer.Id == id && !customer.IsDeleted, cancellationToken);

    public Task<bool> TryLockRegistrationAsync(CancellationToken cancellationToken) =>
        TryAcquireAggregateWriteLockAsync(cancellationToken);

    public async Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        await ExistsAsync(
            x => x.Code == code && !x.IsDeleted && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(Customer customer, byte[] rowVersion) =>
        SetOriginalValue(customer, x => x.RowVersion, rowVersion);

    public async Task<CustomerCreditLedger?> GetLedgerByIdempotencyKeyAsync(string key, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<CustomerCreditLedger>(x => x.IdempotencyKey == key, cancellationToken, tracked: false);

    public Task<bool> HasCategoryMembershipAsync(
        Guid customerId,
        Guid categoryId,
        CancellationToken cancellationToken = default) =>
        ExistsRelatedAsync<CustomerCategoryMembership>(
            x => x.CustomerId == customerId && x.CategoryId == categoryId,
            cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetAssignedCategoryIdsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default) =>
        await ProjectRelatedAsync<CustomerCategoryMembership, Guid>(x => x.CustomerId == customerId, x => x.CategoryId, cancellationToken);

    public void AddCategoryMembership(CustomerCategoryMembership membership) =>
        AddRelated(membership);

    public void RemoveCategoryMembership(CustomerCategoryMembership membership) =>
        RemoveRelated(membership);

    public Task<CustomerCategoryMembership?> GetCategoryMembershipAsync(Guid customerId, Guid categoryId, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<CustomerCategoryMembership>(x => x.CustomerId == customerId && x.CategoryId == categoryId, cancellationToken);
}
