using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Commands;

internal sealed class CustomerCommandRepository(CustomersDbContext context) : GenericCommandRepository<Customer, Guid, CustomersDbContext>(context), ICustomerCommandRepository
{
    public async Task<IReadOnlyList<Customer>> FindForRegistrationAsync(string nationalCode, CancellationToken cancellationToken) =>
        await Entities
            .Where(customer => customer.NationalCode == nationalCode)
            .Include(customer => customer.Memberships)
            .OrderBy(customer => customer.Id)
            .Take(2)
            .ToListAsync(cancellationToken);

    public async Task<Customer?> GetWithCreditAsync(Guid id, CancellationToken cancellationToken = default) =>
        await Entities
            .Include(x => x.CreditLedgers)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<Customer?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        await Entities
            .Include(x => x.Stores)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Customer>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await Entities
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Customer>> GetByCodesForUpdateAsync(
        IReadOnlyCollection<string> codes,
        CancellationToken cancellationToken = default)
    {
        if (codes.Count == 0)
        {
            return [];
        }

        return await Entities
            .Where(x => codes.Contains(x.Code))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, Guid>> GetCodeOwnersAsync(
        IReadOnlyCollection<string> codes,
        CancellationToken cancellationToken = default)
    {
        if (codes.Count == 0)
        {
            return new Dictionary<string, Guid>(StringComparer.Ordinal);
        }

        var rows = await Entities
            .AsNoTracking()
            .Where(x => codes.Contains(x.Code))
            .Select(x => new { x.Code, x.Id })
            .ToListAsync(cancellationToken);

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

        List<Guid> existing = await Entities
            .AsNoTracking()
            .Where(x => ids.Contains(x.Id) && !x.IsDeleted)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        return existing.ToHashSet();
    }

    public Task<bool> ExistsUndeletedAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(customer => customer.Id == id && !customer.IsDeleted, cancellationToken);

    public async Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        await Entities.AnyAsync(
            x => x.Code == code && !x.IsDeleted && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(Customer customer, byte[] rowVersion) =>
        SetOriginalValue(customer, x => x.RowVersion, rowVersion);

    public async Task<CustomerCreditLedger?> GetLedgerByIdempotencyKeyAsync(string key, CancellationToken cancellationToken = default) =>
        await Set<CustomerCreditLedger>().AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);

    public Task<bool> HasCategoryMembershipAsync(
        Guid customerId,
        Guid categoryId,
        CancellationToken cancellationToken = default) =>
        Set<CustomerCategoryMembership>().AnyAsync(
            x => x.CustomerId == customerId && x.CategoryId == categoryId,
            cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetAssignedCategoryIdsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default) =>
        await Set<CustomerCategoryMembership>()
            .Where(x => x.CustomerId == customerId)
            .Select(x => x.CategoryId)
            .ToListAsync(cancellationToken);

    public void AddCategoryMembership(CustomerCategoryMembership membership) =>
        Set<CustomerCategoryMembership>().Add(membership);

    public void RemoveCategoryMembership(CustomerCategoryMembership membership) =>
        Set<CustomerCategoryMembership>().Remove(membership);

    public Task<CustomerCategoryMembership?> GetCategoryMembershipAsync(Guid customerId, Guid categoryId, CancellationToken cancellationToken = default) =>
        Set<CustomerCategoryMembership>().FirstOrDefaultAsync(x => x.CustomerId == customerId && x.CategoryId == categoryId, cancellationToken);
}
