using OrderPro.Modules.Identity.Domain.Users;
using System.Reflection;
using OrderPro.Modules.Identity.Infrastructure;

namespace OrderPro.Modules.Identity.ArchitectureTests.Abstractions;

#pragma warning disable CA1515
public abstract class BaseTest
{
    protected static readonly Assembly ApplicationAssembly = typeof(Identity.Application.AssemblyReference).Assembly;
    protected static readonly Assembly DomainAssembly = typeof(User).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(IdentityInfrastructure).Assembly;
    protected static readonly Assembly PresentationAssembly = typeof(Identity.Presentation.AssemblyReference).Assembly;
}
#pragma warning restore CA1515