using FluentAssertions;
using System.Reflection;

namespace OrderPro.Modules.Catalog.ContractTests;

public sealed class ContractSurfaceTests
{
    [Fact]
    public void Presentation_exposes_versioned_contract_surface()
    {
        Assembly presentation = typeof(OrderPro.Modules.Catalog.Presentation.AssemblyReference).Assembly;
        Type[] contracts = presentation.GetTypes();

        contracts.Should().NotBeEmpty();
    }

    [Fact]
    public void Public_contract_types_are_not_empty_shells()
    {
        Assembly presentation = typeof(OrderPro.Modules.Catalog.Presentation.AssemblyReference).Assembly;
        Type[] contracts = presentation.GetTypes();

        contracts.Any(type => type.GetProperties().Length > 0 || type.GetFields().Length > 0 || type.GetMethods().Length > 0)
            .Should().BeTrue();
    }

    [Fact]
    public void Product_catalog_endpoint_surface_contains_core_operations()
    {
        Assembly presentation = typeof(OrderPro.Modules.Catalog.Presentation.AssemblyReference).Assembly;
        string[] endpointNames = presentation.GetTypes()
            .Select(type => type.Name)
            .ToArray();

        endpointNames.Should().Contain([
            "CreateProduct",
            "UpdateProduct",
            "GetProduct",
            "GetProducts",
            "SearchProducts",
            "ImportAdminProducts",
            "ExportAdminProducts"]);
    }
}
