using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Bootstrapper;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Infrastructure;
using OrderPro.Modules.FieldSales.Infrastructure.Database;
using OrderPro.Modules.FieldSales.PublicApi;

namespace OrderPro.Modules.FieldSales.ArchitectureTests.Layers;

public sealed class FieldSalesMigrationArchitectureTests
{
    [Fact]
    public void Mapped_entities_generic_ports_and_model_are_complete()
    {
        using FieldSalesDbContext context = new(new DbContextOptionsBuilder<FieldSalesDbContext>()
            .UseSqlServer("Server=unused;Database=fixture;Integrated Security=True").Options);
        Type[] entities = [.. typeof(SalesRoute).Assembly.GetTypes().Where(type => typeof(Entity<Guid>).IsAssignableFrom(type) && !type.IsAbstract)];
        Assert.Equal(12, entities.Length);
        Assert.Equal(3, entities.Count(type => typeof(AggregateRoot<Guid>).IsAssignableFrom(type)));
        Assert.All(entities, type =>
        {
            Assert.NotNull(context.Model.FindEntityType(type));
            Assert.True(type.BaseType!.IsGenericType);
            Assert.Equal(typeof(Guid), type.BaseType.GetGenericArguments()[0]);
        });
        Assert.False(context.Database.HasPendingModelChanges());
        Assert.IsAssignableFrom<ModuleDbContext>(context);
        Assert.DoesNotContain(typeof(FieldSalesDbContext).GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly),
            property => property.PropertyType.IsGenericType && property.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>));
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges(false));
        Assert.Throws<InvalidOperationException>(() => { _ = context.SaveChangesAsync(TestContext.Current.CancellationToken); });
        Assert.Throws<InvalidOperationException>(() => { _ = context.SaveChangesAsync(false, TestContext.Current.CancellationToken); });
    }

    [Fact]
    public async Task Actual_bootstrapper_resolves_all_generic_ports_and_typed_queries()
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=fixture;User ID=writer;Password=unused",
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=fixture;User ID=reader;Password=unused"
        };
        IServiceCollection services = new ServiceCollection().AddLogging().AddFieldSalesModule(configuration);
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        Type[] commandPorts = [.. typeof(SalesRoute).Assembly.GetTypes().Where(type => type.IsInterface &&
            type.GetInterfaces().Any(IsGenericCommand))];
        Assert.Equal(11, commandPorts.Length);
        foreach (Type port in commandPorts)
        {
            object repository = scope.ServiceProvider.GetRequiredService(port);
            Assert.Equal(typeof(GenericCommandRepository<,,>), repository.GetType().BaseType!.GetGenericTypeDefinition());
            Assert.Same(repository, scope.ServiceProvider.GetRequiredService(port));
        }
        Type[] queryPorts = [.. FieldSalesModule.ApplicationAssembly.GetTypes().Where(type => type.IsInterface &&
            typeof(IQueryRepository).IsAssignableFrom(type))];
        Assert.Equal(9, queryPorts.Length);
        foreach (Type port in queryPorts)
        {
            object repository = scope.ServiceProvider.GetRequiredService(port);
            Assert.Contains(repository.GetType().GetConstructors().SelectMany(ctor => ctor.GetParameters()), parameter =>
                parameter.ParameterType.IsGenericType && parameter.ParameterType.GetGenericTypeDefinition() == typeof(IDapperQueryExecutor<>));
        }
        Assert.IsAssignableFrom<EfUnitOfWork<FieldSalesDbContext>>(scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        Assert.Contains(services, registration => registration.ServiceType == typeof(IFieldSalesApi));
        Assert.Contains(services, registration => registration.ServiceType == typeof(IFieldSalesVisitApi));
        Assert.DoesNotContain(typeof(FieldSalesInfrastructure).Assembly.GetReferencedAssemblies(), reference => reference.Name == "OrderPro.Modules.FieldSales.Presentation");
    }

    [Fact]
    public void Application_has_no_direct_raw_store_or_command_repo_on_query_handlers()
    {
        Type[] types = FieldSalesModule.ApplicationAssembly.GetTypes();
        Type[] queries = [.. types.Where(type => type.GetInterfaces().Any(contract =>
            contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)))];
        Assert.Equal(30, queries.Length);
        Assert.All(queries, query =>
        {
            Assert.DoesNotContain(query.GetConstructors().SelectMany(ctor => ctor.GetParameters()), parameter =>
                parameter.ParameterType.GetInterfaces().Any(IsGenericCommand)
                || parameter.ParameterType == typeof(IDbConnectionFactory));
        });
        Assert.Equal(29, types.Count(type => type.GetInterfaces().Any(contract => contract.IsGenericType
            && (contract.GetGenericTypeDefinition() == typeof(ICommandHandler<>)
                || contract.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)))));
        Assert.DoesNotContain(types.SelectMany(type => type.GetConstructors()).SelectMany(ctor => ctor.GetParameters()), parameter =>
            parameter.ParameterType.IsGenericType && parameter.ParameterType.GetGenericTypeDefinition() == typeof(IBusinessIdempotencyStore<>));
    }

    [Fact]
    public void Physical_layout_and_legacy_http_boundaries_match_the_reference()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        string module = Path.Combine(root.FullName, "src", "Modules", "FieldSales", "src");
        string domain = Path.Combine(module, "OrderPro.Modules.FieldSales.Domain");
        foreach (string file in new[] { "SalesLines/Aggregate/SalesLine.cs", "SalesRoutes/Aggregate/SalesRoute.cs", "Visitors/Aggregate/VisitorProfile.cs" })
        {
            Assert.True(File.Exists(Path.Combine(domain, file)), file);
        }

        string infra = Path.Combine(module, "OrderPro.Modules.FieldSales.Infrastructure");
        string[] repositories = [.. Directory.EnumerateFiles(infra, "*CommandRepository.cs", SearchOption.AllDirectories)
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))];
        Assert.Equal(11, repositories.Length);
        Assert.All(repositories, file => Assert.EndsWith(Path.DirectorySeparatorChar + "Commands", Path.GetDirectoryName(file), StringComparison.Ordinal));
        string[] queries = [.. Directory.EnumerateFiles(infra, "*QueryRepository.cs", SearchOption.AllDirectories)
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))];
        Assert.Equal(9, queries.Length);
        Assert.All(queries, file => Assert.EndsWith(Path.DirectorySeparatorChar + "Queries", Path.GetDirectoryName(file), StringComparison.Ordinal));

        Assert.True(File.Exists(Path.Combine(module, "OrderPro.Modules.FieldSales.Bootstrapper", "Composition", "FieldSalesModule.cs")));
        Assert.True(File.Exists(Path.Combine(module, "OrderPro.Modules.FieldSales.Application", "Visits", "PublicApi", "FieldSalesVisitApi.cs")));
        Assert.True(File.Exists(Path.Combine(module, "OrderPro.Modules.FieldSales.PublicApi", "Visits", "IFieldSalesVisitApi.cs")));
        Assert.True(File.Exists(Path.Combine(module, "OrderPro.Modules.FieldSales.Presentation", "Visits", "Commands", "OpenVisitorStoreSession.cs")));

        string[] httpFiles = Directory.Exists(Path.Combine(infra, "Http"))
            ? Directory.GetFiles(Path.Combine(infra, "Http"), "*.cs", SearchOption.AllDirectories) : [];
        Assert.Empty(httpFiles);
        Assert.DoesNotContain(typeof(FieldSalesInfrastructure).Assembly.GetTypes().SelectMany(type => type.GetConstructors())
            .SelectMany(ctor => ctor.GetParameters()), parameter => parameter.ParameterType == typeof(HttpClient)
                || parameter.ParameterType == typeof(IHttpClientFactory));
    }
    private static bool IsGenericCommand(Type type) => type.IsGenericType &&
        type.GetGenericTypeDefinition() == typeof(IGenericCommandRepository<,>);
}
