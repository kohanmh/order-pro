using OrderPro.Modules.Catalog.Bootstrapper;
using System.Data.Common;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetArchTest.Rules;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.ArchitectureTests.Abstractions;
using OrderPro.Modules.Catalog.Infrastructure;
using OrderPro.Modules.Catalog.Infrastructure.Database;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Catalog.ArchitectureTests.Layers;

public sealed class CatalogPersistenceTests : BaseTest
{
    private static readonly Type[] DomainRepositories = DomainAssembly.GetTypes()
        .Where(type => type.IsInterface && type.Name.EndsWith("Repository", StringComparison.Ordinal))
        .ToArray();

    [Fact]
    public void Query_slices_do_not_depend_on_command_persistence()
    {
        Types.InAssembly(ApplicationAssembly)
            .That().ResideInNamespaceMatching(@"\.Queries(?:\.|$)")
            .ShouldNot().HaveDependencyOnAny([typeof(IUnitOfWork).FullName!, .. DomainRepositories.Select(type => type.FullName!)])
            .GetResult().ShouldBeSuccessful();
    }

    [Fact]
    public void Command_repositories_and_unit_of_work_use_the_catalog_context()
    {
        using ServiceProvider provider = CreateProvider(new ReadProbe());
        using IServiceScope scope = provider.CreateScope();
        Type unit = scope.ServiceProvider.GetRequiredService<IUnitOfWork>().GetType();
        Assert.Equal(typeof(EfUnitOfWork<CatalogDbContext>), unit.BaseType);
        Assert.IsAssignableFrom<ModuleDbContext>(scope.ServiceProvider.GetRequiredService<CatalogDbContext>());
        Assert.Contains(scope.ServiceProvider.GetRequiredService<ITransactionExecutor<IUnitOfWork>>().GetType().GenericTypeArguments,
            type => type == typeof(CatalogDbContext));

        Assert.NotEmpty(DomainRepositories);
        foreach (Type contract in DomainRepositories)
        {
            Type implementation = scope.ServiceProvider.GetRequiredService(contract).GetType();
            if (contract == typeof(OrderPro.Modules.Catalog.Domain.VendorProductReadModels.IVendorProductReadModelRepository))
            {
                // A technical projection with its vendor-product key, outside the aggregate repository hierarchy.
                Assert.Equal(typeof(CatalogDbContext), Assert.Single(Assert.Single(implementation.GetConstructors()).GetParameters()).ParameterType);
                continue;
            }

            Type? baseType = implementation.BaseType;
            Assert.NotNull(baseType);
            Assert.Equal(typeof(GenericCommandRepository<,,>), baseType.GetGenericTypeDefinition());
            Assert.Equal(typeof(CatalogDbContext), baseType.GenericTypeArguments[2]);
        }
    }

    [Fact]
    public void Command_handlers_using_domain_repositories_require_the_catalog_unit_of_work()
    {
        Type[] handlers = ApplicationAssembly.GetTypes().Where(type => type.GetInterfaces().Any(contract =>
            contract.IsGenericType && (contract.GetGenericTypeDefinition() == typeof(ICommandHandler<>)
                || contract.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)))).ToArray();
        Type[][] dependencies = handlers.Select(handler => Assert.Single(handler.GetConstructors()).GetParameters()
            .Select(parameter => parameter.ParameterType).ToArray()).ToArray();
        Type[][] persistenceHandlers = dependencies.Where(parameters => parameters.Any(DomainRepositories.Contains)).ToArray();

        Assert.NotEmpty(persistenceHandlers);
        Assert.All(persistenceHandlers, parameters => Assert.Contains(typeof(IUnitOfWork), parameters));
    }

    [Fact]
    public async Task Configured_executor_rejects_foreign_schema_and_batch_writes_before_opening_a_read_connection()
    {
        var probe = new ReadProbe();
        using ServiceProvider provider = CreateProvider(probe);
        using IServiceScope scope = provider.CreateScope();
        Type queryModule = InfrastructureAssembly.GetType("OrderPro.Modules.Catalog.Infrastructure.CatalogQueryModule", throwOnError: true)!;
        Type executorContract = typeof(IDapperQueryExecutor<>).MakeGenericType(queryModule);
        object executor = scope.ServiceProvider.GetRequiredService(executorContract);
        MethodInfo execute = executorContract.GetMethod(nameof(IDapperQueryExecutor<object>.QueryBatchAsync))!.MakeGenericMethod(typeof(IReadOnlyList<int>));
        CancellationToken token = TestContext.Current.CancellationToken;

        Task ExecuteAsync(string sql) => (Task)execute.Invoke(executor,
            [QueryConsistency.Eventual, "catalog.ArchitectureProbe", sql, null, QueryResultSet.Read<int>(), token])!;

        await Assert.ThrowsAsync<InvalidOperationException>(() => ExecuteAsync("SELECT Id FROM pricing.Vendors;"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ExecuteAsync("SELECT 1; DELETE FROM catalog.Products;"));
        Assert.Equal(0, probe.OpenCount);
        await Assert.ThrowsAsync<NotSupportedException>(() => ExecuteAsync("SELECT Id FROM catalog.Products;"));
        Assert.Equal(1, probe.OpenCount);
    }

    [Fact]
    public void Messaging_uses_the_shared_worker_publisher_and_catalog_model()
    {
        using ServiceProvider provider = CreateProvider(new ReadProbe());
        using IServiceScope scope = provider.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Assert.Contains(provider.GetServices<IHostedService>(), worker =>
            worker.GetType().Assembly == typeof(ModuleMessagingRegistration).Assembly
            && worker.GetType().GenericTypeArguments.Contains(typeof(CatalogDbContext)));
        Type marker = InfrastructureAssembly.GetType("OrderPro.Modules.Catalog.Infrastructure.Database.CatalogWriteModule", throwOnError: true)!;
        Assert.NotNull(scope.ServiceProvider.GetRequiredService(typeof(ITransactionalEventPublisher<>).MakeGenericType(marker)));

        Assert.Equal("catalog", db.Model.FindEntityType(typeof(InboxMessage))!.GetSchema());
        Assert.Equal("catalog", db.Model.FindEntityType(typeof(OutboxMessage))!.GetSchema());
        Assert.Equal("catalog", db.Model.FindEntityType(typeof(IdempotencyRecord))!.GetSchema());
        Assert.Null(db.Model.FindEntityType(typeof(InboxMessageConsumer)));
        Assert.Null(db.Model.FindEntityType(typeof(OutboxMessageConsumer)));
        Assert.DoesNotContain(db.Model.GetEntityTypes(), entity => entity.GetTableName() is "MutationReceipts" or "InboxState" or "OutboxState");
    }

    [Fact]
    public void Catalog_assemblies_reference_foreign_modules_only_through_contracts()
    {
        Assembly[] assemblies = [DomainAssembly, ApplicationAssembly, InfrastructureAssembly, PresentationAssembly, typeof(ICatalogApi).Assembly];
        string[] foreignImplementations = assemblies.SelectMany(assembly => assembly.GetReferencedAssemblies())
            .Select(reference => reference.Name!)
            .Where(name => name.StartsWith("OrderPro.Modules.", StringComparison.Ordinal)
                && !name.StartsWith("OrderPro.Modules.Catalog.", StringComparison.Ordinal)
                && !name.EndsWith(".PublicApi", StringComparison.Ordinal)
                && !name.EndsWith(".IntegrationEvents", StringComparison.Ordinal))
            .Distinct()
            .ToArray();

        Assert.Empty(foreignImplementations);
    }

    private static ServiceProvider CreateProvider(ReadProbe probe)
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=CatalogArchitecture;User ID=fixture_read;Password=unused",
            ["ConnectionStrings:WriteDatabase"] = "Server=localhost;Database=CatalogArchitecture;Integrated Security=True"
        };

        return new ServiceCollection()
            .AddLogging()
            .AddCatalogModule(configuration)
            .AddKeyedSingleton<IDbConnectionFactory>(InfrastructureAssembly.GetType("OrderPro.Modules.Catalog.Infrastructure.CatalogQueryModule", throwOnError: true)!, probe)
            .BuildServiceProvider();
    }

    private sealed class ReadProbe : IDbConnectionFactory
    {
        public int OpenCount { get; private set; }

        public ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            OpenCount++;
            throw new NotSupportedException();
        }
    }

}
