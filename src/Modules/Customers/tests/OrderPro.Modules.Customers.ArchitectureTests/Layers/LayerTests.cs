using NetArchTest.Rules;
using OrderPro.Modules.Customers.ArchitectureTests.Abstractions;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Customers.ArchitectureTests.Layers;

public class LayerTests : BaseTest
{
    [Fact]
    public void CustomerApi_uses_application_ports_and_has_a_single_implementation()
    {
        Type facade = Assert.Single(ApplicationAssembly.GetTypes(), type => typeof(ICustomerApi).IsAssignableFrom(type));
        Assert.Equal("OrderPro.Modules.Customers.Application.PublicApi", facade.Namespace);
        Assert.DoesNotContain(InfrastructureAssembly.GetTypes(), type => typeof(ICustomerApi).IsAssignableFrom(type));

        Types.InAssembly(ApplicationAssembly)
            .That().HaveName("CustomerApi")
            .Should().NotHaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore", "Dapper", "System.Data.Common", "Microsoft.Extensions.Configuration",
                "OrderPro.Modules.Customers.Application.Customers.Queries.Access.IAccessQueryRepository",
                "OrderPro.Modules.Customers.Domain.Aggregates")
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void DomainLayer_ShouldNotHaveDependencyOn_ApplicationLayer()
    {
        Types.InAssembly(DomainAssembly)
            .Should()
            .NotHaveDependencyOn(ApplicationAssembly.GetName().Name)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void DomainLayer_ShouldNotHaveDependencyOn_InfrastructureLayer()
    {
        Types
            .InAssembly(DomainAssembly)
            .Should()
            .NotHaveDependencyOn(InfrastructureAssembly.GetName().Name)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void ApplicationLayer_ShouldNotHaveDependencyOn_InfrastructureLayer()
    {
        Types.InAssembly(ApplicationAssembly)
            .Should()
            .NotHaveDependencyOn(InfrastructureAssembly.GetName().Name)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void ApplicationLayer_ShouldNotHaveDependencyOn_PresentationLayer()
    {
        Types.InAssembly(ApplicationAssembly)
            .Should()
            .NotHaveDependencyOn(PresentationAssembly.GetName().Name)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void PresentationLayer_ShouldNotHaveDependencyOn_InfrastructureLayer()
    {
        Types.InAssembly(PresentationAssembly)
            .Should()
            .NotHaveDependencyOn(InfrastructureAssembly.GetName().Name)
            .GetResult()
            .ShouldBeSuccessful();
    }
}
