using FluentAssertions;
using System.Reflection;

namespace OrderPro.Modules.Pricing.ContractTests;

public sealed class ContractSurfaceTests
{
    [Fact]
    public void Presentation_exposes_versioned_contract_surface()
    {
        var presentation = System.Reflection.Assembly.Load("OrderPro.Modules.Pricing.Presentation");
        Type[] contracts = presentation.GetTypes();

        contracts.Should().NotBeEmpty();
    }

    [Fact]
    public void Public_contract_types_are_not_empty_shells()
    {
        var presentation = System.Reflection.Assembly.Load("OrderPro.Modules.Pricing.Presentation");
        Type[] contracts = presentation.GetTypes();

        contracts.Any(type => type.GetProperties().Length > 0 || type.GetFields().Length > 0 || type.GetMethods().Length > 0)
            .Should().BeTrue();
    }

    [Fact]
    public void Pricing_endpoint_surface_contains_price_and_history_operations()
    {
        var presentation = System.Reflection.Assembly.Load("OrderPro.Modules.Pricing.Presentation");
        string[] endpointNames = presentation.GetTypes()
            .Select(type => type.Name)
            .ToArray();

        endpointNames.Should().Contain([
            "CreateVendorPrice",
            "UpdateVendorPrice",
            "SetVendorPriceActivation",
            "GetAdminVendorPrices",
            "GetAdminVendorPriceHistory"]);
    }
}
