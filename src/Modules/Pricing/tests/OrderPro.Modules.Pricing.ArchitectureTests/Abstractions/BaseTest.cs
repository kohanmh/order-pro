using OrderPro.Modules.Pricing.Domain.Vendors;
using System.Reflection;
using OrderPro.Modules.Pricing.Infrastructure;

namespace OrderPro.Modules.Pricing.ArchitectureTests.Abstractions;

#pragma warning disable CA1515
public abstract class BaseTest
{
    protected static readonly Assembly ApplicationAssembly = typeof(Pricing.Application.AssemblyReference).Assembly;
    protected static readonly Assembly DomainAssembly = typeof(Vendor).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(PricingInfrastructure).Assembly;
    protected static readonly Assembly PresentationAssembly = typeof(Pricing.Presentation.AssemblyReference).Assembly;
}
#pragma warning restore CA1515