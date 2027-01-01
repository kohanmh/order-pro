using OrderPro.Modules.Ordering.Domain.Orders;
using System.Reflection;
using OrderPro.Modules.Ordering.Infrastructure;

namespace OrderPro.Modules.Ordering.ArchitectureTests.Abstractions;

#pragma warning disable CA1515
public abstract class BaseTest
{
    protected static readonly Assembly ApplicationAssembly = System.Reflection.Assembly.Load("OrderPro.Modules.Ordering.Application");
    protected static readonly Assembly DomainAssembly = typeof(Order).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(OrderingInfrastructure).Assembly;
    protected static readonly Assembly PresentationAssembly = System.Reflection.Assembly.Load("OrderPro.Modules.Ordering.Presentation");
}
#pragma warning restore CA1515
