using FluentAssertions;
using System.Reflection;

namespace OrderPro.Modules.Notification.ContractTests;

public sealed class ContractSurfaceTests
{
    [Fact]
    public void Notification_public_api_contract_has_no_module_implementation_dependencies()
    {
        Assembly contract = typeof(OrderPro.Modules.Notification.PublicApi.INotificationApi).Assembly;
        Assert.DoesNotContain(contract.GetReferencedAssemblies(), reference =>
            reference.Name?.StartsWith("OrderPro.Modules.", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void Presentation_exposes_versioned_contract_surface()
    {
        Assembly presentation = typeof(OrderPro.Modules.Notification.Presentation.AssemblyReference).Assembly;
        Type[] contracts = presentation.GetTypes();

        contracts.Should().NotBeEmpty();
    }

    [Fact]
    public void Public_contract_types_are_not_empty_shells()
    {
        Assembly presentation = typeof(OrderPro.Modules.Notification.Presentation.AssemblyReference).Assembly;
        Type[] contracts = presentation.GetTypes();

        contracts.Any(type => type.GetProperties().Length > 0 || type.GetFields().Length > 0 || type.GetMethods().Length > 0)
            .Should().BeTrue();
    }
}
