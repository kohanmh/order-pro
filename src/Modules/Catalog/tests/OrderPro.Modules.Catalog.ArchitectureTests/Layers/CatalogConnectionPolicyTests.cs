using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Catalog.Bootstrapper;

namespace OrderPro.Modules.Catalog.ArchitectureTests.Layers;

public sealed class CatalogConnectionPolicyTests
{
    private const string Read = "Server=unused;Database=catalog_test;User ID=fixture_read;Password=unused";
    private const string Write = "Server=unused;Database=catalog_test;User ID=fixture_write;Password=unused";

    [Theory]
    [InlineData(null, Write, "ReadDatabase")]
    [InlineData(Read, null, "WriteDatabase")]
    [InlineData("Server=unused;Database=catalog_test;Integrated Security=true", Write, "ReadDatabase")]
    [InlineData(Read, "Server=unused;User ID=fixture_write;Password=unused", "WriteDatabase")]
    [InlineData(Read, Write + ";Application Intent=ReadOnly", "WriteDatabase")]
    [InlineData(Read, Write + ";Database=other", "same database")]
    [InlineData(Read, "Server=unused;Database=catalog_test;User ID=FIXTURE_READ;Password=other", "different SQL logins")]
    [InlineData("Server=unused;InvalidOption=secret-sentinel", Write, "ReadDatabase")]
    public void Startup_rejects_invalid_or_unseparated_connections(string? read, string? write, string message)
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = read,
            ["ConnectionStrings:WriteDatabase"] = write
        };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddCatalogModule(configuration));
        Assert.Contains(message, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-sentinel", error.ToString(), StringComparison.Ordinal);
    }
}
