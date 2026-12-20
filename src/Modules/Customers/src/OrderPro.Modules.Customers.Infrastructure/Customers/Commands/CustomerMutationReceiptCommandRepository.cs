using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Commands;

internal sealed class CustomerMutationReceiptCommandRepository(CustomersDbContext context)
    : GenericCommandRepository<CustomerMutationReceipt, Guid, CustomersDbContext>(context), ICustomerMutationReceiptCommandRepository
{
    public Task<CustomerMutationReceipt?> GetByKeyAsync(string key, CancellationToken cancellationToken = default) =>
        Entities.AsNoTracking().SingleOrDefaultAsync(x => x.Key == key, cancellationToken);

    public void Insert(CustomerMutationReceipt receipt) =>
        Add(receipt);
}
