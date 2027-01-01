using OrderPro.Modules.Finance.Domain.Invoices;
using System.Reflection;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.ArchitectureTests.Abstractions;

#pragma warning disable CA1515
public abstract class BaseTest
{
    protected static readonly Assembly ApplicationAssembly = System.Reflection.Assembly.Load("OrderPro.Modules.Finance.Application");
    protected static readonly Assembly DomainAssembly = typeof(Invoice).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(FinanceDbContext).Assembly;
    protected static readonly Assembly PresentationAssembly = System.Reflection.Assembly.Load("OrderPro.Modules.Finance.Presentation");
}
#pragma warning restore CA1515