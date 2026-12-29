using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Bootstrapper;

namespace OrderPro.Modules.Customers.ArchitectureTests.Layers;

public sealed class CustomersConnectionPolicyTests
{
    private const string ValidRead = "Server=unused;Database=customers_test;User ID=fixture_read;Password=unused";
    private const string ValidWrite = "Server=unused;Database=customers_test;User ID=fixture_write;Password=unused";

    [Theory]
    [InlineData(ValidRead, null, "WriteDatabase")]
    [InlineData(ValidRead, " ", "WriteDatabase")]
    [InlineData("Database=customers_test;User ID=fixture_read;Password=unused", ValidWrite, "ReadDatabase")]
    [InlineData("Server=unused;User ID=fixture_read;Password=unused", ValidWrite, "ReadDatabase")]
    [InlineData("Server=unused;Database=customers_test;Integrated Security=true", ValidWrite, "ReadDatabase")]
    [InlineData("Server=unused;Database=customers_test;User ID=fixture_read", ValidWrite, "ReadDatabase")]
    [InlineData("Server=unused;Database=customers_test;Password=unused", ValidWrite, "ReadDatabase")]
    [InlineData(ValidRead, "Database=customers_test;User ID=fixture_write;Password=unused", "WriteDatabase")]
    [InlineData(ValidRead, "Server=unused;User ID=fixture_write;Password=unused", "WriteDatabase")]
    [InlineData(ValidRead, "Server=unused;Database=customers_test;User ID=fixture_write", "WriteDatabase")]
    [InlineData(ValidRead, ValidWrite + ";Application Intent=ReadOnly", "WriteDatabase")]
    public void Startup_rejects_invalid_connection_configuration(string? read, string? write, string invalidKey)
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = read,
            ["ConnectionStrings:WriteDatabase"] = write
        };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddCustomersModule(configuration));

        Assert.Contains(invalidKey, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ReadDatabase")]
    [InlineData("WriteDatabase")]
    public void Malformed_connection_diagnostics_do_not_expose_configuration_secrets(string key)
    {
        const string sentinel = "test-password-do-not-expose";
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = ValidRead,
            ["ConnectionStrings:WriteDatabase"] = ValidWrite
        };
        configuration[$"ConnectionStrings:{key}"] = $"Server=unused;Password={sentinel};UnsupportedOption=true";

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddCustomersModule(configuration));

        Assert.Contains(key, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(sentinel, error.ToString(), StringComparison.Ordinal);
    }
}
