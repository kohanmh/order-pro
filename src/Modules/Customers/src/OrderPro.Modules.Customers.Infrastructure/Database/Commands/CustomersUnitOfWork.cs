using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Infrastructure.Database.Commands;

internal sealed class CustomersUnitOfWork(CustomersDbContext context)
    : EfUnitOfWork<CustomersDbContext>(context), ICustomersUnitOfWork;
