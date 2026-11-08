using FluentAssertions;
using System.Reflection;

namespace OrderPro.Modules.Notification.IntegrationTests;

public sealed class PersistenceBoundaryTests
{
    [Fact]
    public void Infrastructure_contains_persistence_boundary()
    {
        var infrastructure = Assembly.Load("OrderPro.Modules.Notification.Infrastructure");
        infrastructure.GetTypes().Any(type =>
            type.Name.Contains("DbContext", StringComparison.Ordinal) ||
            type.Name.Contains("Repository", StringComparison.Ordinal) ||
            type.Namespace?.Contains("Persistence", StringComparison.Ordinal) == true).Should().BeTrue();
    }

    [Fact]
    public void Infrastructure_contains_database_model_or_migrations()
    {
        var infrastructure = Assembly.Load("OrderPro.Modules.Notification.Infrastructure");
        infrastructure.GetTypes().Any(type =>
            type.Name.Contains("DbContext", StringComparison.Ordinal) ||
            type.Namespace?.Contains("Migrations", StringComparison.Ordinal) == true ||
            type.Name.Contains("Configuration", StringComparison.Ordinal)).Should().BeTrue();
    }
}
