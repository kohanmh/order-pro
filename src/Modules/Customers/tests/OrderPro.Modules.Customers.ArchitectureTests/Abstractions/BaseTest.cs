using OrderPro.Modules.Customers.Domain.Customers;
using System.Reflection;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.ArchitectureTests.Abstractions;

#pragma warning disable CA1515
public abstract class BaseTest
{
    protected static readonly Assembly ApplicationAssembly = typeof(Customers.Application.AssemblyReference).Assembly;
    protected static readonly Assembly DomainAssembly = typeof(Customer).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(CustomersDbContext).Assembly;
    protected static readonly Assembly PresentationAssembly = typeof(Customers.Presentation.AssemblyReference).Assembly;
}
#pragma warning restore CA1515