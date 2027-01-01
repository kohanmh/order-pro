using System.Reflection;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Inventory.Infrastructure;

namespace OrderPro.Modules.Inventory.ArchitectureTests.Abstractions;

#pragma warning disable CA1515
public abstract class BaseTest
{
    protected static readonly Assembly ApplicationAssembly = System.Reflection.Assembly.Load("OrderPro.Modules.Inventory.Application");
    protected static readonly Assembly DomainAssembly = typeof(Warehouse).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(InventoryInfrastructure).Assembly;
    protected static readonly Assembly PresentationAssembly = System.Reflection.Assembly.Load("OrderPro.Modules.Inventory.Presentation");
}
#pragma warning restore CA1515