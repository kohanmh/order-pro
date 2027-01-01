using System.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Api.Extensions;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class ModuleMigrationTests
{
    private static readonly string[] ModuleNames =
    [
        "Assistant", "Catalog", "Customers", "DataImport", "Engagement", "FieldSales", "Finance",
        "Identity", "Inventory", "MarketingIntel", "Notification", "Ordering", "Pricing", "SalesAi"
    ];

    [Fact]
    public void Discovery_includes_new_registered_subclasses_once_and_excludes_other_contexts()
    {
        var services = new ServiceCollection();
        services.AddDbContext<ProbeContext>();
        services.AddScoped<ProbeContext>();
        services.AddDbContext<OtherContext>();
        services.AddScoped<ModuleDbContext, ProbeContext>();
        services.AddScoped(typeof(OpenContext<>));
        services.AddKeyedScoped<OtherContext>("other");

        Assert.Equal([typeof(ProbeContext)], MigrationExtensions.DiscoverModuleDbContexts(services));
    }

    [Fact]
    public async Task All_host_module_contexts_are_discovered_with_their_own_migration_configuration()
    {
        const string write = "Server=localhost;Database=OrderProMigrationMetadata;User ID=writer;Password=unused;TrustServerCertificate=True";
        IServiceCollection services = RegisterModules(write);
        Type[] contexts = MigrationExtensions.DiscoverModuleDbContexts(services);

        AssertCurrentModuleContexts(contexts);
        await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        foreach (Type type in contexts)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            var context = (ModuleDbContext)scope.ServiceProvider.GetRequiredService(type);
            var expected = new SqlConnectionStringBuilder(write);
            var actual = new SqlConnectionStringBuilder(context.Database.GetConnectionString());
            Assert.Equal(expected.DataSource, actual.DataSource);
            Assert.Equal(expected.InitialCatalog, actual.InitialCatalog);
            Assert.Equal(expected.UserID, actual.UserID);
            Assert.Equal(expected.ApplicationIntent, actual.ApplicationIntent);
            var options = RelationalOptionsExtension.Extract(context.GetService<IDbContextOptions>());
            Assert.Equal(context.Model.GetDefaultSchema(), options.MigrationsHistoryTableSchema);
            Assert.Equal("__EFMigrationsHistory", options.MigrationsHistoryTableName);
            Assert.NotEmpty(context.Database.GetMigrations());
        }
    }

    [Fact]
    public async Task All_module_migrations_apply_and_repeat_on_a_disposable_sql_database()
    {
        string? server = Environment.GetEnvironmentVariable("ORDERPRO_MIGRATION_TEST_SQL");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(server), "Requires a dedicated SQL Server migration test connection.");
        CancellationToken ct = TestContext.Current.CancellationToken;
        string database = $"OrderProMigrationTest_{Guid.NewGuid():N}";
        var settings = new SqlConnectionStringBuilder(server) { InitialCatalog = "master", Pooling = false };
        await using var master = new SqlConnection(settings.ConnectionString);
        await master.OpenAsync(ct);
        settings.InitialCatalog = database;

        IServiceCollection services = RegisterModules(settings.ConnectionString);
        Type[] contexts = MigrationExtensions.DiscoverModuleDbContexts(services);
        AssertCurrentModuleContexts(contexts);

        try
        {
            await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
            var app = new ApplicationBuilder(provider);

            app.ApplyMigrations(services);
            await AssertAllApplied(provider, contexts, ct);

            // A second startup must not attempt to replay applied migrations.
            app.ApplyMigrations(services);
            await AssertAllApplied(provider, contexts, ct);
        }
        finally
        {
            await using SqlCommand drop = master.CreateCommand();
            drop.CommandText = """
                IF DB_ID(@name) IS NOT NULL
                BEGIN
                    DECLARE @quoted nvarchar(258) = QUOTENAME(@name);
                    DECLARE @sql nvarchar(max) = N'ALTER DATABASE ' + @quoted
                        + N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ' + @quoted;
                    EXEC sys.sp_executesql @sql;
                END
                """;
            drop.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = database;
            await drop.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    private static async Task AssertAllApplied(IServiceProvider provider, Type[] contexts, CancellationToken ct)
    {
        foreach (Type type in contexts)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            var context = (ModuleDbContext)scope.ServiceProvider.GetRequiredService(type);
            string[] expected = context.Database.GetMigrations().ToArray();
            Assert.NotEmpty(expected);
            Assert.Equal(expected, (await context.Database.GetAppliedMigrationsAsync(ct)).ToArray());
            Assert.Empty(await context.Database.GetPendingMigrationsAsync(ct));
        }
    }

    private static ServiceCollection RegisterModules(string write)
    {
        var read = new SqlConnectionStringBuilder(write)
        {
            UserID = "migration_metadata_read",
            Password = "unused-test-password",
            IntegratedSecurity = false
        };
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:WriteDatabase"] = write,
                ["ConnectionStrings:ReadDatabase"] = read.ConnectionString
            }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(configuration);
        services.AddOrderProModules(ModuleRegistrationExtensions.DiscoverModules(), module => configuration.ForModule(module.Name));
        return services;
    }

    private static void AssertCurrentModuleContexts(Type[] contexts)
    {
        // Explicit acceptance inventory, not the runtime migration list.
        Assert.Equal(
            ModuleNames
                .Select(name => $"{name}DbContext"),
            contexts.Select(type => type.Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(typeof(OrderSagaDbContext), contexts);
    }

    private abstract class IntermediateContext(DbContextOptions options) : ModuleDbContext(options);
    private sealed class ProbeContext(DbContextOptions<ProbeContext> options) : IntermediateContext(options);
    private sealed class OtherContext(DbContextOptions<OtherContext> options) : DbContext(options);
    private sealed class OpenContext<T>(DbContextOptions<OpenContext<T>> options) : ModuleDbContext(options);
}
