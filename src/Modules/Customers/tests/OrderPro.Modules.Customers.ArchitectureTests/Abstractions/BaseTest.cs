using OrderPro.Modules.Customers.Domain.Customers;
using System.Reflection;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.ArchitectureTests.Abstractions;

#pragma warning disable CA1515
public abstract class BaseTest
{
    protected static readonly Assembly ApplicationAssembly = System.Reflection.Assembly.Load("OrderPro.Modules.Customers.Application");
    protected static readonly Assembly DomainAssembly = typeof(Customer).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(CustomersDbContext).Assembly;
    protected static readonly Assembly PresentationAssembly = System.Reflection.Assembly.Load("OrderPro.Modules.Customers.Presentation");
}
#pragma warning restore CA1515