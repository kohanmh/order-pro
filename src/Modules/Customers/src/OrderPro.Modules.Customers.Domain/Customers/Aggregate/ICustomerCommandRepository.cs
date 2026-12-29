using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
namespace OrderPro.Modules.Customers.Domain.Customers;

public interface ICustomerCommandRepository : IGenericCommandRepository<Customer, Guid>
{
    Task<Customer?> GetWithCreditAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Customer?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);
    Task LoadStoresForArchiveAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Customer>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Customer>> GetByCodesForUpdateAsync(
        IReadOnlyCollection<string> codes,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, Guid>> GetCodeOwnersAsync(
        IReadOnlyCollection<string> codes,
        CancellationToken cancellationToken = default);


    Task<IReadOnlySet<Guid>> GetExistingIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<bool> TryLockRegistrationAsync(CancellationToken cancellationToken);
    Task<bool> ExistsUndeletedAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Customer>> FindForRegistrationAsync(string nationalCode, CancellationToken cancellationToken);
    Task<CustomerCreditLedger?> GetLedgerByIdempotencyKeyAsync(string key, CancellationToken cancellationToken = default);
    void SetOriginalRowVersion(Customer customer, byte[] rowVersion);
    Task<bool> HasCategoryMembershipAsync(Guid customerId, Guid categoryId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> GetAssignedCategoryIdsAsync(Guid customerId, CancellationToken cancellationToken = default);
    void AddCategoryMembership(CustomerCategoryMembership membership);
    void RemoveCategoryMembership(CustomerCategoryMembership membership);
    Task<CustomerCategoryMembership?> GetCategoryMembershipAsync(
        Guid customerId,
        Guid categoryId,
        CancellationToken cancellationToken = default);
}
