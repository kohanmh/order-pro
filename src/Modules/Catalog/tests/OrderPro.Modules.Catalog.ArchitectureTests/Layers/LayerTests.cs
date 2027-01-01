using OrderPro.Modules.Catalog.Bootstrapper;
using NetArchTest.Rules;
using System.Reflection;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.Modules.Catalog.ArchitectureTests.Abstractions;

namespace OrderPro.Modules.Catalog.ArchitectureTests.Layers;

public class LayerTests : BaseTest
{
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

    [Fact]
    public void Bootstrapper_owns_composition_without_reversing_layer_dependencies()
    {
        System.Reflection.Assembly bootstrapper = typeof(CatalogModule).Assembly;
        string?[] references = [.. bootstrapper.GetReferencedAssemblies().Select(reference => reference.Name)];
        Assert.Same(ApplicationAssembly, CatalogModule.ApplicationAssembly);
        Assert.Contains(ApplicationAssembly.GetName().Name, references);
        Assert.Contains(InfrastructureAssembly.GetName().Name, references);
        Assert.Contains(bootstrapper.GetCustomAttributes<AssemblyMetadataAttribute>(), attribute =>
            attribute.Key == "OrderPro.ModuleProject" && attribute.Value == PresentationAssembly.GetName().Name);
        Assert.Same(PresentationAssembly, ModuleAssemblyDiscovery.PresentationOf<CatalogBootstrapper>());
        foreach (System.Reflection.Assembly layer in new[] { DomainAssembly, ApplicationAssembly, InfrastructureAssembly, PresentationAssembly })
        {
            Assert.DoesNotContain(layer.GetReferencedAssemblies(), reference => reference.Name == bootstrapper.GetName().Name);
        }

        Assert.DoesNotContain(InfrastructureAssembly.GetReferencedAssemblies(), reference =>
            reference.Name == PresentationAssembly.GetName().Name);
    }
}
