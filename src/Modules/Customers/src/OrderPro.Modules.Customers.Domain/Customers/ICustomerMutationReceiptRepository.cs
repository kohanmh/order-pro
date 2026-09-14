namespace OrderPro.Modules.Customers.Domain.Customers;

public interface ICustomerMutationReceiptRepository
{
    Task<CustomerMutationReceipt?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);
    void Insert(CustomerMutationReceipt receipt);
}
