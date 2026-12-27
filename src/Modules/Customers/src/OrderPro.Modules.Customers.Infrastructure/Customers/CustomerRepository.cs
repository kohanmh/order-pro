using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Customers;

internal sealed class CustomerRepository(CustomersDbContext context) : ICustomerRepository
{
    public async Task<IReadOnlyList<Customer>> FindForRegistrationAsync(string nationalCode, CancellationToken cancellationToken) =>
        await context.Customers
            .Where(customer => customer.NationalCode == nationalCode)
            .Include(customer => customer.Memberships)
            .OrderBy(customer => customer.Id)
            .Take(2)
            .ToListAsync(cancellationToken);

    public void Delete(Customer customer) => context.Customers.Remove(customer);

    public async Task<Customer?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Customers.FindAsync([id], cancellationToken);

    public async Task<Customer?> GetWithCreditAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Customers
            .Include(x => x.CreditLedgers)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<Customer?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Customers
            .Include(x => x.Stores)
            .Include(x => x.CategoryMemberships)
            .Include(x => x.Memberships)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Customer>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await context.Customers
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

        return await context.Customers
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

        var rows = await context.Customers
            .AsNoTracking()
            .Where(x => codes.Contains(x.Code))
            .Select(x => new { x.Code, x.Id })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(x => x.Code, x => x.Id, StringComparer.Ordinal);
    }

    public void Insert(Customer customer) => context.Customers.Add(customer);

    public async Task<IReadOnlySet<Guid>> GetExistingIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new HashSet<Guid>();
        }

        List<Guid> existing = await context.Customers
            .AsNoTracking()
            .Where(x => ids.Contains(x.Id) && !x.IsDeleted)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        return existing.ToHashSet();
    }

    public async Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Customers.AnyAsync(x => x.Id == id && !x.IsDeleted, cancellationToken);

    public async Task LockAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!context.Database.IsRelational())
        {
            return;
        }

        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
             SELECT [Id]
             FROM [customers].[Customers] WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
             WHERE [Id] = {id}
             """,
            cancellationToken);
    }

    public async Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        await context.Customers.AnyAsync(
            x => x.Code == code && !x.IsDeleted && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(Customer customer, byte[] rowVersion) =>
        context.Entry(customer).Property(x => x.RowVersion).OriginalValue = rowVersion;

    public async Task<CustomerCreditLedger?> GetLedgerByIdempotencyKeyAsync(string key, CancellationToken cancellationToken = default) =>
        await context.CustomerCreditLedgers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);

    public Task<bool> HasCategoryMembershipAsync(
        Guid customerId,
        Guid categoryId,
        CancellationToken cancellationToken = default) =>
        context.CustomerCategoryMemberships.AnyAsync(
            x => x.CustomerId == customerId && x.CategoryId == categoryId,
            cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetAssignedCategoryIdsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default) =>
        await context.CustomerCategoryMemberships
            .Where(x => x.CustomerId == customerId)
            .Select(x => x.CategoryId)
            .ToListAsync(cancellationToken);

    public void AddCategoryMembership(CustomerCategoryMembership membership) =>
        context.CustomerCategoryMemberships.Add(membership);

    public void RemoveCategoryMembership(CustomerCategoryMembership membership) =>
        context.CustomerCategoryMemberships.Remove(membership);

    public Task<CustomerCategoryMembership?> GetCategoryMembershipAsync(Guid customerId, Guid categoryId, CancellationToken cancellationToken = default) =>
        context.CustomerCategoryMemberships.FirstOrDefaultAsync(x => x.CustomerId == customerId && x.CategoryId == categoryId, cancellationToken);
}
