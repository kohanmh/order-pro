using System.Reflection;
using System.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Api.Extensions;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;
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
    public async Task All_module_command_services_share_one_scoped_context_and_outbox_interceptor()
    {
        const string write = "Server=localhost;Database=OrderProPersistenceMetadata;User ID=writer;Password=unused;TrustServerCertificate=True";
        IServiceCollection services = RegisterModules(write);
        Type[] contexts = MigrationExtensions.DiscoverModuleDbContexts(services);
        AssertCurrentModuleContexts(contexts);
        await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        await using AsyncServiceScope first = provider.CreateAsyncScope();
        await using AsyncServiceScope second = provider.CreateAsyncScope();
        foreach (Type contextType in contexts)
        {
            Type unitBase = typeof(EfUnitOfWork<>).MakeGenericType(contextType);
            ServiceDescriptor unitDescriptor = Assert.Single(services, descriptor =>
                !descriptor.IsKeyedService && descriptor.ImplementationType is Type implementation
                && unitBase.IsAssignableFrom(implementation));
            Type contract = unitDescriptor.ServiceType;
            Assert.True(typeof(ICommandUnitOfWork).IsAssignableFrom(contract));
            Type sessionType = typeof(CommandRepositoryContext<>).MakeGenericType(contextType);
            Type transactionType = typeof(ITransactionExecutor<>).MakeGenericType(contract);
            Type interceptorType = typeof(UnifiedDomainOutboxInterceptor<>).MakeGenericType(contextType);
            foreach (Type serviceType in new[] { contextType, typeof(DbContextOptions<>).MakeGenericType(contextType),
                         contract, sessionType, transactionType, interceptorType })
            {
                ServiceDescriptor descriptor = Assert.Single(services, item => item.ServiceType == serviceType);
                Assert.False(descriptor.IsKeyedService);
                Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
                object instance = first.ServiceProvider.GetRequiredService(serviceType);
                Assert.Same(instance, first.ServiceProvider.GetRequiredService(serviceType));
                Assert.NotSame(instance, second.ServiceProvider.GetRequiredService(serviceType));
            }

            var context = (ModuleDbContext)first.ServiceProvider.GetRequiredService(contextType);
            object unit = first.ServiceProvider.GetRequiredService(contract);
            object session = first.ServiceProvider.GetRequiredService(sessionType);
            Assert.True((bool)unitBase.GetMethod("Owns", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(unit, [context])!);
            Assert.Same(context, sessionType.GetProperty("Context", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(session));
            // Unified Inbox deliberately aliases the transaction executor to its owner-aware wrapper.
            Type inboxTransaction = typeof(ModuleInboxTransactionExecutor<,>).MakeGenericType(contextType, contract);
            Assert.Same(first.ServiceProvider.GetRequiredService(inboxTransaction),
                first.ServiceProvider.GetRequiredService(transactionType));
            CoreOptionsExtension options = context.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()!;
            IInterceptor interceptor = Assert.Single(options.Interceptors!, interceptor => interceptor.GetType() == interceptorType);
            Assert.Same(first.ServiceProvider.GetRequiredService(interceptorType), interceptor);
        }

        // The separate Ordering Saga context retains its own history and is not a ModuleDbContext.
        OrderSagaDbContext saga = first.ServiceProvider.GetRequiredService<OrderSagaDbContext>();
        var sagaOptions = RelationalOptionsExtension.Extract(saga.GetService<IDbContextOptions>());
        Assert.Equal("__OrderSagaMigrationsHistory", sagaOptions.MigrationsHistoryTableName);
        Assert.Equal("ordering", sagaOptions.MigrationsHistoryTableSchema);
        var expectedSaga = new SqlConnectionStringBuilder(write);
        var actualSaga = new SqlConnectionStringBuilder(saga.Database.GetConnectionString());
        Assert.Equal(expectedSaga.DataSource, actualSaga.DataSource);
        Assert.Equal(expectedSaga.InitialCatalog, actualSaga.InitialCatalog);
        Assert.Equal(expectedSaga.UserID, actualSaga.UserID);
        Assert.Equal(expectedSaga.ApplicationIntent, actualSaga.ApplicationIntent);
        Assert.Empty(saga.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()?.Interceptors ?? []);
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
