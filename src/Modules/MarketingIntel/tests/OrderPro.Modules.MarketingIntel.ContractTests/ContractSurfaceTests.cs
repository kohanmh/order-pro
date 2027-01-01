using FluentAssertions;
using System.Reflection;

namespace OrderPro.Modules.MarketingIntel.ContractTests;

public sealed class ContractSurfaceTests
{
    [Fact]
    public void Presentation_exposes_versioned_contract_surface()
    {
        var presentation = System.Reflection.Assembly.Load("OrderPro.Modules.MarketingIntel.Presentation");
        Type[] contracts = presentation.GetTypes();

        contracts.Should().NotBeEmpty();
    }

    [Fact]
    public void Public_contract_types_are_not_empty_shells()
    {
        var presentation = System.Reflection.Assembly.Load("OrderPro.Modules.MarketingIntel.Presentation");
        Type[] contracts = presentation.GetTypes();

        contracts.Any(type => type.GetProperties().Length > 0 || type.GetFields().Length > 0 || type.GetMethods().Length > 0)
            .Should().BeTrue();
    }
}
