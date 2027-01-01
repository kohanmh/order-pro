using OrderPro.Modules.Catalog.Domain.Brands;
using System.Reflection;
using OrderPro.Modules.Catalog.Infrastructure;

namespace OrderPro.Modules.Catalog.ArchitectureTests.Abstractions;

#pragma warning disable CA1515
public abstract class BaseTest
{
    protected static readonly Assembly ApplicationAssembly = System.Reflection.Assembly.Load("OrderPro.Modules.Catalog.Application");
    protected static readonly Assembly DomainAssembly = typeof(Brand).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(CatalogInfrastructure).Assembly;
    protected static readonly Assembly PresentationAssembly = System.Reflection.Assembly.Load("OrderPro.Modules.Catalog.Presentation");
}
#pragma warning restore CA1515