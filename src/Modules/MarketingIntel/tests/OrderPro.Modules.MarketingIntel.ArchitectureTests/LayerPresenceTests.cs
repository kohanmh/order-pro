using FluentAssertions;
using System.Reflection;

namespace OrderPro.Modules.MarketingIntel.ArchitectureTests;

public sealed class LayerPresenceTests
{
    [Fact]
    public void Application_and_presentation_layers_are_loadable()
    {
        Assembly application = typeof(OrderPro.Modules.MarketingIntel.Application.AssemblyReference).Assembly;
        Assembly presentation = typeof(OrderPro.Modules.MarketingIntel.Presentation.AssemblyReference).Assembly;

        application.GetTypes().Should().NotBeEmpty();
        presentation.GetTypes().Should().NotBeEmpty();
    }

    [Fact]
    public void Application_exposes_use_cases_or_abstractions()
    {
        Assembly application = typeof(OrderPro.Modules.MarketingIntel.Application.AssemblyReference).Assembly;
        application.GetTypes().Any(type =>
            type.Namespace?.Contains(".Abstractions", StringComparison.Ordinal) == true ||
            type.Name.EndsWith("Handler", StringComparison.Ordinal) ||
            type.Name.EndsWith("Command", StringComparison.Ordinal)).Should().BeTrue();
    }
}
