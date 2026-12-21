namespace OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;

public interface ICustomerMutationReceiptCommandRepository
{
    Task<CustomerMutationReceipt?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<CustomerMutationReceipt?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);
    void Insert(CustomerMutationReceipt receipt);
}
