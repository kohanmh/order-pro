using System.Reflection;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Infrastructure;

namespace OrderPro.Modules.FieldSales.ArchitectureTests.Abstractions;

#pragma warning disable CA1515
public abstract class BaseTest
{
    protected static readonly Assembly ApplicationAssembly = typeof(FieldSales.Application.AssemblyReference).Assembly;
    protected static readonly Assembly DomainAssembly = typeof(SalesRoute).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(FieldSalesInfrastructure).Assembly;
    protected static readonly Assembly PresentationAssembly = typeof(FieldSales.Presentation.AssemblyReference).Assembly;
}
#pragma warning restore CA1515