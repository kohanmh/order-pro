using System.Reflection;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Infrastructure;

namespace OrderPro.Modules.Finance.ArchitectureTests.Abstractions;

#pragma warning disable CA1515
public abstract class BaseTest
{
    protected static readonly Assembly ApplicationAssembly = typeof(Finance.Application.AssemblyReference).Assembly;
    protected static readonly Assembly DomainAssembly = typeof(Invoice).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(FinanceModule).Assembly;
    protected static readonly Assembly PresentationAssembly = typeof(Finance.Presentation.AssemblyReference).Assembly;
}
#pragma warning restore CA1515