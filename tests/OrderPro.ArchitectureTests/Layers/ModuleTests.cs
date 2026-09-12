using System.Reflection;
using NetArchTest.Rules;
using OrderPro.ArchitectureTests.Abstractions;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Infrastructure;

namespace OrderPro.ArchitectureTests.Layers;

public class ModuleTests : BaseTest
{
    [Fact]
    public void IdentityModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [CustomersNamespace];
        string[] integrationEventsModules =
        [
            CustomersIntegrationEventsNamespace
        ];

        List<Assembly> identityAssemblies =
        [
            typeof(User).Assembly,
            Modules.Identity.Application.AssemblyReference.Assembly,
            Modules.Identity.Presentation.AssemblyReference.Assembly,
            typeof(IdentityModule).Assembly
        ];

        Types.InAssemblies(identityAssemblies)
            .That()
            .DoNotHaveDependencyOnAny(integrationEventsModules)
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }
    [Fact]
    public void CustomersModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace];
        string[] integrationEventsModules =
        [
            IdentityIntegrationEventsNamespace
        ];

        List<Assembly> customersAssemblies =
        [
            typeof(Customer).Assembly,
            Modules.Customers.Application.AssemblyReference.Assembly,
            Modules.Customers.Presentation.AssemblyReference.Assembly,
            typeof(CustomersModule).Assembly
        ];

        Types.InAssemblies(customersAssemblies)
            .That()
            .DoNotHaveDependencyOnAny(integrationEventsModules)
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

}