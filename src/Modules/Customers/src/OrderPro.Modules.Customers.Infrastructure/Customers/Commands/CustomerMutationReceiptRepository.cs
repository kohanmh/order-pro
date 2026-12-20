using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Customers;

internal sealed class CustomerMutationReceiptRepository(CustomersDbContext context)
    : GenericRepository<CustomerMutationReceipt, Guid, CustomersDbContext>(context), ICustomerMutationReceiptRepository
{
    public Task<CustomerMutationReceipt?> GetByKeyAsync(string key, CancellationToken cancellationToken = default) =>
        Entities.AsNoTracking().SingleOrDefaultAsync(x => x.Key == key, cancellationToken);

    public void Insert(CustomerMutationReceipt receipt) =>
        Add(receipt);
}
