using System.Reflection;
using System.Xml.Linq;
using Asp.Versioning;
using MassTransit;
using MassTransit.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Mono.Cecil;
using Microsoft.Extensions.Options;
using NetArchTest.Rules;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Customers.ArchitectureTests.Abstractions;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.IntegrationEvents;
using Quartz;

namespace OrderPro.Modules.Customers.ArchitectureTests.Layers;

public sealed class CustomersCompositionTests : BaseTest
{
    private const string Customers = "OrderPro.Modules.Customers.";
    private const string BuildingBlocks = "OrderPro.BuildingBlocks.";

    [Fact]
    public void Project_references_match_the_customers_composition_boundary()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        var expected = new Dictionary<string, string[]>
        {
            ["Domain"] = [BuildingBlocks + "Domain"],
            ["Application"] = [Customers + "Domain", Customers + "PublicApi", BuildingBlocks + "Application",
                "OrderPro.Modules.Identity.PublicApi", "OrderPro.Modules.Pricing.PublicApi"],
            ["Presentation"] = [Customers + "Application", BuildingBlocks + "Presentation",
                "OrderPro.Modules.Identity.IntegrationEvents"],
            ["Infrastructure"] = [Customers + "Application", Customers + "Domain",
                BuildingBlocks + "Infrastructure", "OrderPro.Modules.Identity.IntegrationEvents"],
            ["Bootstrapper"] = [Customers + "Application", Customers + "Infrastructure", Customers + "Presentation"],
            ["PublicApi"] = [BuildingBlocks + "Domain"],
            ["IntegrationEvents"] = []
        };

        foreach ((string layer, string[] references) in expected)
        {
            string name = Customers + layer;
            string project = Path.Combine(root.FullName, "src", "Modules", "Customers", "src", name, name + ".csproj");
            Assert.Equal(references.Order(StringComparer.Ordinal), ProjectReferences(project).Order(StringComparer.Ordinal));
        }

        string host = Path.Combine(root.FullName, "src", "API", "OrderPro.Api", "OrderPro.Api.csproj");
        Assert.Equal(Customers + "Bootstrapper", Assert.Single(ProjectReferences(host),
            name => name.StartsWith(Customers, StringComparison.Ordinal)));
        XElement solution = XDocument.Load(Path.Combine(root.FullName, "OrderPro.slnx")).Root!;
        Assert.Contains(solution.Descendants("Project"), project => ((string?)project.Attribute("Path"))?
            .EndsWith("/OrderPro.Modules.Customers.Bootstrapper.csproj", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void Compiled_boundaries_keep_contracts_and_composition_independent_of_persistence_types()
    {
        Assembly bootstrapper = typeof(CustomersModule).Assembly;
        Assert.DoesNotContain(typeof(ModuleInboxRegistration).Assembly.GetReferencedAssemblies(),
            reference => reference.Name?.StartsWith("OrderPro.Modules.", StringComparison.Ordinal) == true);
        foreach (Assembly layer in new[] { DomainAssembly, ApplicationAssembly, PresentationAssembly, InfrastructureAssembly })
        {
            Assert.DoesNotContain(layer.GetReferencedAssemblies(), reference => reference.Name == bootstrapper.GetName().Name);
        }

        Assert.DoesNotContain(DomainAssembly.GetReferencedAssemblies(), reference => reference.Name == Customers + "Presentation");
        Types.InAssembly(InfrastructureAssembly).Should().NotHaveDependencyOn(Customers + "Presentation")
            .GetResult().ShouldBeSuccessful();
        Types.InAssembly(ApplicationAssembly).Should().NotHaveDependencyOn("MassTransit")
            .GetResult().ShouldBeSuccessful();
        Types.InAssembly(bootstrapper).Should().NotHaveDependencyOnAny("Dapper", "Microsoft.EntityFrameworkCore",
            "System.Data.Common", Customers + "Infrastructure.Database", Customers + "Domain")
            .GetResult().ShouldBeSuccessful();

        Assembly api = typeof(ICustomerApi).Assembly;
        Assembly events = typeof(IntegrationEvents.Class1).Assembly;
        foreach (Assembly contract in new[] { api, events })
        {
            Types.InAssembly(contract).Should()
                .NotHaveDependencyOnAny(Customers + "Domain", Customers + "Application",
                    Customers + "Infrastructure", Customers + "Presentation", "Dapper", "Microsoft.EntityFrameworkCore")
                .GetResult().ShouldBeSuccessful();
        }

        Assert.All(events.GetTypes(), type => Assert.False(ContainsEntity(type)));
    }

    [Fact]
    public void Customers_use_cases_and_adapters_cannot_bypass_the_transactional_publisher()
    {
        string[] directPublishers =
        [
            typeof(IEventBus).FullName!, typeof(IBus).FullName!, typeof(IPublishEndpoint).FullName!,
            typeof(ISendEndpointProvider).FullName!, typeof(ISendEndpoint).FullName!
        ];
        foreach (Assembly assembly in new[] { ApplicationAssembly, PresentationAssembly, InfrastructureAssembly, typeof(CustomersModule).Assembly })
        {
            Types.InAssembly(assembly).Should().NotHaveDependencyOnAny(directPublishers)
                .GetResult().ShouldBeSuccessful();
            using var compiled = AssemblyDefinition.ReadAssembly(assembly.Location);
            Assert.DoesNotContain(compiled.MainModule.GetMemberReferences(), member =>
                member.DeclaringType.Namespace.StartsWith("MassTransit", StringComparison.Ordinal) && member.Name is "Publish" or "Send");
            Assert.DoesNotContain(compiled.MainModule.GetTypeReferences(), reference =>
                reference.Namespace.StartsWith("OrderPro.Modules.", StringComparison.Ordinal)
                && !reference.Namespace.StartsWith(Customers, StringComparison.Ordinal)
                && reference.Namespace.Contains(".Infrastructure", StringComparison.Ordinal));
        }

        Assert.DoesNotContain(ApplicationAssembly.GetReferencedAssemblies(),
            reference => reference.Name == typeof(ModuleInboxRegistration).Assembly.GetName().Name);
    }

    [Fact]
    public void Unified_messaging_uses_one_scoped_module_publisher_and_excludes_older_workers()
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true",
            [DependencyInjection.UnifiedMessagingEnabledKey] = "true"
        };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication([CustomersModule.ApplicationAssembly]);
        services.AddCustomersModule(configuration);
        Assert.Throws<InvalidOperationException>(() => services.AddCustomersInboxHandlers(PresentationAssembly, configuration));

        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IHostedService));
        Assert.DoesNotContain(InfrastructureAssembly.GetTypes(), type => typeof(IHostedService).IsAssignableFrom(type));

        ServiceDescriptor publisher = Assert.Single(services, descriptor =>
            descriptor.ServiceType == typeof(ITransactionalEventPublisher<CustomersWriteModule>));
        Assert.Equal(ServiceLifetime.Scoped, publisher.Lifetime);
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(IConfigureOptions<QuartzOptions>)
            && descriptor.ImplementationType?.Name == "ConfigureProcessInboxJob");
        Assert.DoesNotContain(typeof(ModuleMessagingModel).Assembly.GetReferencedAssemblies(),
            reference => reference.Name?.StartsWith("OrderPro.Modules.", StringComparison.Ordinal) == true);

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope first = provider.CreateScope();
        using IServiceScope second = provider.CreateScope();
        ITransactionalEventPublisher<CustomersWriteModule> firstPublisher =
            first.ServiceProvider.GetRequiredService<ITransactionalEventPublisher<CustomersWriteModule>>();
        Assert.Same(firstPublisher, first.ServiceProvider.GetRequiredService<ITransactionalEventPublisher<CustomersWriteModule>>());
        Assert.NotSame(firstPublisher, second.ServiceProvider.GetRequiredService<ITransactionalEventPublisher<CustomersWriteModule>>());

        configuration[DependencyInjection.ConsumerOutboxEnabledKey] = "true";
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddCustomersModule(configuration));
        configuration[DependencyInjection.ConsumerOutboxEnabledKey] = "false";
        configuration["Customers:Messaging:TransactionalOutbox:Enabled"] = "true";
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddCustomersModule(configuration));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Customers_inbox_modes_are_exclusive_and_keep_the_shared_publisher(bool useConsumerOutbox)
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true",
            [DependencyInjection.ConsumerOutboxEnabledKey] = useConsumerOutbox.ToString()
        };
        var baseline = new ServiceCollection();
        baseline.AddMassTransit(bus => bus.UsingInMemory());

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication([CustomersModule.ApplicationAssembly]);
        services.AddSingleton<InsertOutboxMessagesInterceptor>();
        services.AddCustomersModule(configuration);
        Assert.Throws<InvalidOperationException>(() => services.AddCustomersInboxHandlers(PresentationAssembly, configuration));
        services.AddMassTransit(bus =>
        {
            CustomersModule.ConfigureConsumers(configuration)(bus, "architecture-test");
            bus.UsingInMemory();
        });

        Type providerType = typeof(IScopedBusContextProvider<IBus>);
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(IEventBus) && descriptor.IsKeyedService);
        Assert.DoesNotContain(services, descriptor =>
            descriptor.ServiceType == typeof(ITransactionalEventPublisher<CustomersWriteModule>));
        Assert.Equal(Assert.Single(baseline, item => item.ServiceType == providerType).ImplementationType,
            Assert.Single(services, item => item.ServiceType == providerType).ImplementationType);
        Assert.Equal(!useConsumerOutbox, services.Any(item => item.ServiceType == typeof(IConfigureOptions<QuartzOptions>)
            && item.ImplementationType?.Name == "ConfigureProcessInboxJob"));

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope scope = provider.CreateScope();
        IIntegrationEventHandler handler = Assert.Single(IntegrationEventHandlersFactory.GetHandlers(
            typeof(UserRegisteredIntegrationEvent), scope.ServiceProvider, PresentationAssembly));
        Assert.Equal(useConsumerOutbox ? PresentationAssembly : InfrastructureAssembly, handler.GetType().Assembly);
    }

    [Fact]
    public void Bootstrapper_resolves_query_ports_endpoints_and_both_inbox_handlers_with_existing_lifetimes()
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true"
        };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<InsertOutboxMessagesInterceptor>();
        services.AddSingleton<IDbConnectionFactory>(new DbConnectionFactory(
            "Server=(local);Database=test_read;Integrated Security=true"));
        services.AddApplication([CustomersModule.ApplicationAssembly]);
        services.AddCustomersModule(configuration);

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope first = provider.CreateScope();
        using IServiceScope second = provider.CreateScope();

        Type[] ports = [.. ApplicationAssembly.GetTypes().Where(type => type.IsInterface && typeof(IQueryRepository).IsAssignableFrom(type))];
        Assert.Equal(8, ports.Length);
        foreach (Type port in ports)
        {
            Assert.False(port.IsVisible);
            Assert.All(port.GetMethods(), method => Assert.False(ContainsEntity(method.ReturnType), method.Name));
            ServiceDescriptor service = Assert.Single(services, descriptor => !descriptor.IsKeyedService && descriptor.ServiceType == port);
            Assert.Equal(ServiceLifetime.Scoped, service.Lifetime);
            object repository = first.ServiceProvider.GetRequiredService(port);
            Assert.Equal(InfrastructureAssembly, repository.GetType().Assembly);
            Assert.Same(repository, first.ServiceProvider.GetRequiredService(port));
            Assert.NotSame(repository, second.ServiceProvider.GetRequiredService(port));
        }

        IDapperQueryExecutor<CustomersQueryModule> executor = first.ServiceProvider.GetRequiredService<IDapperQueryExecutor<CustomersQueryModule>>();
        Assert.Same(executor, first.ServiceProvider.GetRequiredService<IDapperQueryExecutor<CustomersQueryModule>>());
        Assert.NotSame(executor, second.ServiceProvider.GetRequiredService<IDapperQueryExecutor<CustomersQueryModule>>());

        Type[] endpointTypes = [.. PresentationAssembly.GetTypes().Where(type => !type.IsAbstract && type.IsAssignableTo(typeof(IEndpoint)))];
        Assert.NotEmpty(endpointTypes);
        IEndpoint[] endpoints = [.. provider.GetServices<IEndpoint>()];
        Assert.Equal(endpointTypes.Length, endpoints.Length);
        Assert.All(endpointTypes, type => Assert.Single(endpoints, endpoint => endpoint.GetType() == type));
        ApiVersioningOptions versioning = provider.GetRequiredService<IOptions<ApiVersioningOptions>>().Value;
        Assert.Equal(new ApiVersion(1, 0), versioning.DefaultApiVersion);
        Assert.IsType<UrlSegmentApiVersionReader>(versioning.ApiVersionReader);

        foreach (Type message in new[] { typeof(UserRegisteredIntegrationEvent), typeof(CustomerMobileConfirmedIntegrationEvent) })
        {
            IIntegrationEventHandler handler = Assert.Single(IntegrationEventHandlersFactory.GetHandlers(message, first.ServiceProvider, PresentationAssembly));
            Assert.Equal(InfrastructureAssembly, handler.GetType().Assembly);
            Assert.Equal("IdempotentIntegrationEventHandler`1", handler.GetType().Name);
            Assert.Same(handler, Assert.Single(IntegrationEventHandlersFactory.GetHandlers(message, first.ServiceProvider, PresentationAssembly)));
            Assert.NotSame(handler, Assert.Single(IntegrationEventHandlersFactory.GetHandlers(message, second.ServiceProvider, PresentationAssembly)));
        }
    }

    [Fact]
    public void Messaging_routes_keep_handler_identity_stable_across_versions_and_reject_collisions()
    {
        var routes = new ModuleMessagingRoutes("customers");
        routes.AddInboxHandler<UserRegisteredIntegrationEvent>(PresentationAssembly, "identity", "customers.user-registered");
        routes.AddInboxHandler<UserRegisteredIntegrationEvent>(PresentationAssembly, "identity", "customers.user-registered", 2);

        Assert.Throws<ArgumentException>(() => routes.AddInboxHandler<UserRegisteredIntegrationEvent>(
            PresentationAssembly, "identity", "customers.user-registered", 2));
        Assert.Throws<ArgumentException>(() => routes.AddInboxHandler<UserRegisteredIntegrationEvent>(
            PresentationAssembly, "identity", "customers.registration-alias"));
        Assert.Throws<ArgumentException>(() => routes.AddInboxHandler<CustomerMobileConfirmedIntegrationEvent>(
            PresentationAssembly, "identity", "customers.user-registered", 2));
    }

    private static IEnumerable<string> ProjectReferences(string project) =>
        XDocument.Load(project).Descendants("ProjectReference")
            .Select(reference => Path.GetFileNameWithoutExtension(((string)reference.Attribute("Include")!).Replace('\\', '/')));

    private static bool ContainsEntity(Type type)
    {
        if (type.IsGenericType && type.GetGenericArguments().Any(ContainsEntity))
        {
            return true;
        }

        for (Type? current = type; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(Entity<>))
            {
                return true;
            }
        }

        return false;
    }
}
