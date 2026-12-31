using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Reflection;
using OrderPro.Modules.Engagement.Infrastructure;

namespace OrderPro.Modules.Engagement.ArchitectureTests.Abstractions;

#pragma warning disable CA1515
public abstract class BaseTest
{
    protected static readonly Assembly ApplicationAssembly = typeof(Engagement.Application.AssemblyReference).Assembly;
    protected static readonly Assembly DomainAssembly = typeof(Discount).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(EngagementInfrastructure).Assembly;
    protected static readonly Assembly PresentationAssembly = typeof(Engagement.Presentation.AssemblyReference).Assembly;
}
#pragma warning restore CA1515