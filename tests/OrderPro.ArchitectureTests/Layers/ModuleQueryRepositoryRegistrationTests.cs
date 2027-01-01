using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Api.Extensions;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Clock;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class ModuleQueryRepositoryRegistrationTests
{
    [Fact]
    public void Read_persistence_registration_does_not_accept_an_independent_repository_assembly()
    {
        Assert.DoesNotContain(typeof(ModuleQueryPersistenceExtensions).GetMethods()
                .Where(method => method.Name == nameof(ModuleQueryPersistenceExtensions.AddModuleReadPersistence))
                .SelectMany(method => method.GetParameters()),
            parameter => parameter.ParameterType == typeof(System.Reflection.Assembly));
    }
    [Fact]
    public void Every_module_discovers_its_read_ports_with_the_owning_executor_and_scoped_lifetime()
    {
        using var configuration = new ConfigurationManager();
        configuration["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=test;User ID=fixture_read;Password=unused";
        configuration["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true";
        configuration["DataImport:Source:ConnectionString"] = "Server=unused;Database=source;User ID=fixture_source;Password=unused";
        IModuleBootstrapper[] modules = ModuleRegistrationExtensions.DiscoverModules();

        IServiceCollection services = new ServiceCollection().AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddApplication([.. modules.Select(module => module.ApplicationAssembly)]);
        services.AddOrderProModules(modules, module => configuration.ForModule(module.Name));
        Type[] contexts = MigrationExtensions.DiscoverModuleDbContexts(services);
        Assert.Equal(modules.Length, contexts.Length);

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope firstScope = provider.CreateScope();
        using IServiceScope secondScope = provider.CreateScope();
        var allContracts = new HashSet<Type>();
        foreach (IModuleBootstrapper module in modules)
        {
            Type context = Assert.Single(contexts, type =>
                type.Assembly.GetName().Name == module.ApplicationAssembly.GetName().Name![..^".Application".Length] + ".Infrastructure");
            Type marker = Assert.Single(context.Assembly.DefinedTypes, type => type.Name.EndsWith("QueryModule", StringComparison.Ordinal));
            Type executor = typeof(IDapperQueryExecutor<>).MakeGenericType(marker);
            ServiceDescriptor executorDescriptor = Assert.Single(services, descriptor => descriptor.ServiceType == executor);
            Assert.Equal(ServiceLifetime.Scoped, executorDescriptor.Lifetime);
            ServiceDescriptor readFactory = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IDbConnectionFactory)
                && descriptor.IsKeyedService && Equals(descriptor.ServiceKey, marker));
            Assert.Equal(ServiceLifetime.Scoped, readFactory.Lifetime);
            object firstExecutor = firstScope.ServiceProvider.GetRequiredService(executor);
            Assert.Same(firstExecutor, firstScope.ServiceProvider.GetRequiredService(executor));
            Assert.NotSame(firstExecutor, secondScope.ServiceProvider.GetRequiredService(executor));

            Type[] contracts = [.. module.ApplicationAssembly.DefinedTypes.Where(type => type.IsInterface
                && typeof(IQueryRepository).IsAssignableFrom(type) && !type.ContainsGenericParameters)];
            Type[] repositories = [.. context.Assembly.DefinedTypes.Where(type => type.IsClass && !type.IsAbstract
                && !type.ContainsGenericParameters && typeof(IQueryRepository).IsAssignableFrom(type))];
            if (context.Name == "DataImportDbContext")
            {
                // The external ETL source is not an Application query repository.
                Assert.Empty(contracts);
                Assert.Empty(repositories);
            }
            else
            {
                Assert.NotEmpty(contracts);
                Assert.NotEmpty(repositories);
            }

            foreach (Type implementation in repositories)
            {
                Assert.Contains(implementation.GetConstructors().SelectMany(ctor => ctor.GetParameters()),
                    parameter => parameter.ParameterType == executor);
                Assert.Contains(implementation.GetInterfaces(), type => contracts.Contains(type));
            }

            foreach (Type contract in contracts)
            {
                Assert.True(allContracts.Add(contract));
                Type implementation = Assert.Single(repositories, contract.IsAssignableFrom);
                ServiceDescriptor descriptor = Assert.Single(services, service => service.ServiceType == contract);
                Assert.False(descriptor.IsKeyedService);
                Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
                Assert.Equal(implementation, descriptor.ImplementationType);
                object first = firstScope.ServiceProvider.GetRequiredService(contract);
                Assert.IsType(implementation, first);
                Assert.Same(first, firstScope.ServiceProvider.GetRequiredService(contract));
                Assert.NotSame(first, secondScope.ServiceProvider.GetRequiredService(contract));
            }
        }

        // The marker is never a service itself; module-owned contracts are the public DI surface.
        Assert.Equal(allContracts.OrderBy(type => type.FullName, StringComparer.Ordinal),
            services.Where(service => typeof(IQueryRepository).IsAssignableFrom(service.ServiceType))
                .Select(service => service.ServiceType).OrderBy(type => type.FullName, StringComparer.Ordinal));
    }
}
