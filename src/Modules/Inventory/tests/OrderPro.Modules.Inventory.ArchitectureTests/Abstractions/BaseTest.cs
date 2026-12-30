using System.Reflection;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Inventory.Infrastructure;

namespace OrderPro.Modules.Inventory.ArchitectureTests.Abstractions;

#pragma warning disable CA1515
public abstract class BaseTest
{
    protected static readonly Assembly ApplicationAssembly = typeof(Inventory.Application.AssemblyReference).Assembly;
    protected static readonly Assembly DomainAssembly = typeof(Warehouse).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(InventoryInfrastructure).Assembly;
    protected static readonly Assembly PresentationAssembly = typeof(Inventory.Presentation.AssemblyReference).Assembly;
}
#pragma warning restore CA1515