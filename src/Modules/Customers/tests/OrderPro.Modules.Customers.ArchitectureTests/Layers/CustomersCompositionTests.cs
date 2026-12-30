using System.Reflection;
using System.Xml.Linq;
using Asp.Versioning;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Mono.Cecil;
using Microsoft.Extensions.Options;
using NetArchTest.Rules;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Customers.ArchitectureTests.Abstractions;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.IntegrationEvents;
using Quartz;

namespace OrderPro.Modules.Customers.ArchitectureTests.Layers;

public sealed class CustomersCompositionTests : BaseTest
{
    private const string Customers = "OrderPro.Modules.Customers.";
    private const string BuildingBlocks = "OrderPro.BuildingBlocks.";

    [Fact]
    public void Business_idempotency_resolves_by_module_and_rejects_duplicate_registration()
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=test;User ID=fixture_read;Password=unused",
            ["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true"
        };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCustomersModule(configuration);
        services.AddDbContext<OtherModuleDbContext>(options =>
            options.UseSqlServer("Server=unused;Database=other_test;Integrated Security=true"));
        services.AddModuleBusinessIdempotency<OtherWriteModule, OtherModuleDbContext>();

        ServiceDescriptor registration = Assert.Single(services,
            descriptor => descriptor.ServiceType == typeof(IBusinessIdempotencyStore<CustomersWriteModule>));
        Assert.Equal(ServiceLifetime.Scoped, registration.Lifetime);
        Type expectedPolicy = ApplicationAssembly.GetType(Customers + "Application.Abstractions.Idempotency.CustomersIdempotencyPolicy", throwOnError: true)!;
        Type executorType = typeof(IBusinessIdempotency<CustomersWriteModule>);
        Type policyType = typeof(IIdempotencyPolicy<CustomersWriteModule>);
        Type storeType = typeof(IBusinessIdempotencyStore<CustomersWriteModule>);
        Type concreteStoreType = typeof(ModuleIdempotencyStore<CustomersDbContext>);
        foreach (Type contract in new[] { executorType, policyType, storeType, concreteStoreType })
        {
            ServiceDescriptor descriptor = Assert.Single(services, item => item.ServiceType == contract);
            Assert.False(descriptor.IsKeyedService);
            Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
        }
        Assert.Equal(expectedPolicy, Assert.Single(services, item => item.ServiceType == policyType).ImplementationType);
        Assert.Equal(typeof(GenericBusinessIdempotency<CustomersWriteModule>),
            Assert.Single(services, item => item.ServiceType == executorType).ImplementationType);
        Assert.Equal(typeof(CustomersDbContext), registration.ImplementationType!.GetGenericArguments()[1]);
        Assert.Single(ApplicationAssembly.GetTypes(), type => policyType.IsAssignableFrom(type) && !type.IsAbstract);
        Assert.DoesNotContain(ApplicationAssembly.GetTypes().Concat(InfrastructureAssembly.GetTypes()),
            type => !type.IsAbstract && (executorType.IsAssignableFrom(type) || storeType.IsAssignableFrom(type)
                || typeof(IIdempotencyReservationScope<CustomersWriteModule>).IsAssignableFrom(type)));
        Assert.Throws<InvalidOperationException>(() =>
            services.AddModuleBusinessIdempotency<CustomersWriteModule, OtherModuleDbContext>());

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope first = provider.CreateScope();
        using IServiceScope second = provider.CreateScope();
        IBusinessIdempotencyStore<CustomersWriteModule> customerStore =
            first.ServiceProvider.GetRequiredService<IBusinessIdempotencyStore<CustomersWriteModule>>();
        Assert.Same(customerStore, first.ServiceProvider.GetRequiredService<IBusinessIdempotencyStore<CustomersWriteModule>>());
        Assert.NotSame(customerStore, second.ServiceProvider.GetRequiredService<IBusinessIdempotencyStore<CustomersWriteModule>>());
        Assert.NotSame(customerStore, first.ServiceProvider.GetRequiredService<IBusinessIdempotencyStore<OtherWriteModule>>());
        foreach (Type contract in new[] { executorType, policyType, storeType, concreteStoreType })
        {
            object resolved = first.ServiceProvider.GetRequiredService(contract);
            Assert.Same(resolved, Assert.Single(first.ServiceProvider.GetServices(contract)));
            Assert.NotSame(resolved, second.ServiceProvider.GetRequiredService(contract));
        }
        Assert.IsType<GenericBusinessIdempotency<CustomersWriteModule>>(first.ServiceProvider.GetRequiredService(executorType));
        Assert.IsType(expectedPolicy, first.ServiceProvider.GetRequiredService(policyType));

        Type[] storeDependencies = [.. ApplicationAssembly.GetTypes().SelectMany(type => type.GetConstructors())
            .SelectMany(constructor => constructor.GetParameters())
            .Select(parameter => parameter.ParameterType)
            .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IBusinessIdempotencyStore<>))];
        Assert.Empty(storeDependencies);
        Type[] executorDependencies = [.. ApplicationAssembly.GetTypes().SelectMany(type => type.GetConstructors())
            .SelectMany(constructor => constructor.GetParameters()).Select(parameter => parameter.ParameterType)
            .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IBusinessIdempotency<>))];
        Assert.Equal(12, executorDependencies.Length);
        Assert.All(executorDependencies, type => Assert.Equal(typeof(IBusinessIdempotency<CustomersWriteModule>), type));
        Assert.Null(first.ServiceProvider.GetService<IBusinessIdempotency<OtherWriteModule>>());
        Assert.Throws<InvalidOperationException>(() => services.AddModuleIdempotentExecutor<CustomersWriteModule, ProbePolicy>());
    }

    [Fact]
    public void Strict_composition_rejects_existing_keyed_and_concrete_store_overrides()
    {
        IServiceCollection keyed = new ServiceCollection()
            .AddKeyedScoped<IBusinessIdempotency<CustomersWriteModule>>("alternate", (_, _) => throw new InvalidOperationException());
        Assert.Throws<InvalidOperationException>(() =>
            keyed.AddModuleBusinessIdempotency<CustomersWriteModule, CustomersDbContext, ProbePolicy>());
        IServiceCollection store = new ServiceCollection()
            .AddScoped<ModuleIdempotencyStore<CustomersDbContext>>(_ => throw new InvalidOperationException());
        Assert.Throws<InvalidOperationException>(() =>
            store.AddModuleBusinessIdempotency<CustomersWriteModule, CustomersDbContext, ProbePolicy>());
        IServiceCollection policy = new ServiceCollection()
            .AddKeyedScoped<IIdempotencyPolicy<CustomersWriteModule>>("alternate", (_, _) => new ProbePolicy());
        Assert.Throws<InvalidOperationException>(() =>
            policy.AddModuleIdempotentExecutor<CustomersWriteModule, ProbePolicy>());
    }

    private sealed class ProbePolicy : IIdempotencyPolicy<CustomersWriteModule>
    {
        public Error KeyRequired => Error.None;
        public Error Conflict(string operationName) => Error.None;
        public IdempotencyIdentity CreateIdentity(string operationName, string key) => new(operationName, "module", key);
    }

    private sealed class OtherWriteModule;

    private sealed class OtherModuleDbContext(DbContextOptions<OtherModuleDbContext> options) : DbContext(options);

    [Fact]
    public void Project_references_match_the_customers_composition_boundary()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        string configPath = Path.Combine(root.FullName, "src", "Modules", "Customers", "src", "CustomersPersistence.globalconfig");
        string[] settings = File.ReadAllLines(configPath);
        Assert.Contains("orderpro_persistence_idempotency_executor = true", settings);
        Assert.Contains("orderpro_persistence_idempotency_write_module = " + typeof(CustomersWriteModule).FullName, settings);
        string ownerSetting = Assert.Single(settings, entry => entry.StartsWith("orderpro_persistence_idempotency_definition_owners = ", StringComparison.Ordinal));
        string[] owners = ownerSetting[(ownerSetting.IndexOf('=') + 1)..].Trim().Split('|');
        Assert.Equal(4, owners.Length);
        Assert.All(owners, owner =>
        {
            Type definition = ApplicationAssembly.GetType(owner, throwOnError: true)!;
            Assert.False(definition.IsPublic);
            Assert.DoesNotContain("Handler", definition.Name, StringComparison.Ordinal);
        });

        var expected = new Dictionary<string, string[]>
        {
            ["Domain"] = [BuildingBlocks + "Domain"],
            ["Application"] = [Customers + "Domain", Customers + "PublicApi", BuildingBlocks + "Application",
                "OrderPro.Modules.Identity.PublicApi", "OrderPro.Modules.Pricing.PublicApi"],
            ["Presentation"] = [Customers + "Application", BuildingBlocks + "Presentation",
                "OrderPro.Modules.Identity.IntegrationEvents"],
            ["Infrastructure"] = [Customers + "Application", Customers + "Domain",
                BuildingBlocks + "Infrastructure", "OrderPro.Modules.Identity.IntegrationEvents", "OrderPro.Modules.Ordering.PublicApi"],
            ["Bootstrapper"] = [Customers + "Application", Customers + "Infrastructure", Customers + "Presentation"],
            ["PublicApi"] = [BuildingBlocks + "Domain"],
            ["IntegrationEvents"] = []
        };

        foreach ((string layer, string[] references) in expected)
        {
            string name = Customers + layer;
            string project = Path.Combine(root.FullName, "src", "Modules", "Customers", "src", name, name + ".csproj");
            const string analyzer = BuildingBlocks + "Analyzers";
            XElement analyzerReference = Assert.Single(XDocument.Load(project).Descendants("ProjectReference"),
                reference => ((string?)reference.Attribute("Include"))?.EndsWith(analyzer + ".csproj", StringComparison.Ordinal) == true);
            Assert.Equal("Analyzer", (string?)analyzerReference.Attribute("OutputItemType"));
            Assert.Equal("false", (string?)analyzerReference.Attribute("ReferenceOutputAssembly"));
            Assert.Equal(references.Append(analyzer).Order(StringComparer.Ordinal), ProjectReferences(project).Order(StringComparer.Ordinal));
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

        Assembly api = typeof(ICustomerDirectoryApi).Assembly;
        var events = Assembly.Load(Customers + "IntegrationEvents");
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
    public void Runtime_model_maps_only_unified_messaging_tables_in_the_customers_schema()
    {
        DbContextOptions<CustomersDbContext> options = new DbContextOptionsBuilder<CustomersDbContext>()
            .UseSqlServer("Server=unused;Database=test;Integrated Security=true").Options;
        using var context = new CustomersDbContext(options);
        ITable[] tables = [.. context.Model.GetRelationalModel().Tables];
        Assert.All(tables, table => Assert.Equal("customers", table.Schema));
        foreach (string active in new[] { "InboxMessages", "OutboxMessages", "IdempotencyRecords" })
        {
            Assert.Single(tables, table => table.Name == active);
        }

        string[] retired = ["InboxMessageConsumers", "InboxState", "OutboxMessage", "OutboxMessageConsumers",
            "OutboxState", "CustomerMutationReceipts"];
        Assert.DoesNotContain(tables, table => retired.Contains(table.Name, StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void Unified_messaging_uses_one_scoped_module_publisher_and_excludes_older_workers()
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=test;User ID=fixture_read;Password=unused",
            ["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true",
            ["Customers:Messaging:Unified:Enabled"] = "true"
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
    }

    [Theory]
    [InlineData("Customers:Messaging:UseConsumerOutbox", "true")]
    [InlineData("Customers:Messaging:TransactionalOutbox:Enabled", "true")]
    [InlineData("Customers:Messaging:Unified:Enabled", "false")]
    [InlineData("Customers:Messaging:Unified:ReadLegacyReceipts", "true")]
    public void Customers_rejects_retired_messaging_modes_in_both_composition_paths(string key, string value)
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=test;User ID=fixture_read;Password=unused",
            ["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true",
            [key] = value
        };
        InvalidOperationException moduleError = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddCustomersModule(configuration));
        InvalidOperationException consumerError = Assert.Throws<InvalidOperationException>(
            () => CustomersModule.ConfigureConsumers(configuration));
        Assert.Contains("Customers requires Unified messaging", moduleError.Message, StringComparison.Ordinal);
        Assert.Equal(moduleError.Message, consumerError.Message);
    }

    [Fact]
    public void Read_persistence_requires_an_explicit_connection_and_accepts_a_shared_login()
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=unused;User ID=fixture_write;Password=unused"
        };
        IServiceCollection services = new ServiceCollection()
            .AddSingleton<IDbConnectionFactory>(new DbConnectionFactory("Server=unused;Database=unused;Integrated Security=true"));

        Assert.Contains("ReadDatabase",
            Assert.Throws<InvalidOperationException>(() => services.AddCustomersModule(configuration)).Message, StringComparison.Ordinal);

        configuration["ConnectionStrings:ReadDatabase"] = configuration["ConnectionStrings:WriteDatabase"];
        Assert.NotEmpty(new ServiceCollection().AddCustomersModule(configuration));
    }

    [Fact]
    public void Read_persistence_requires_the_write_catalog_and_allows_a_different_endpoint()
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = "Server=write-listener;Database=customers_test;User ID=fixture_write;Password=unused",
            ["ConnectionStrings:ReadDatabase"] = "Data Source=read-replica;Initial Catalog=other_test;UID=fixture_read;PWD=unused;ApplicationIntent=ReadOnly"
        };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddCustomersModule(configuration));
        Assert.Contains("same database catalog name", error.Message, StringComparison.Ordinal);

        configuration["ConnectionStrings:ReadDatabase"] =
            "Data Source=read-replica;Initial Catalog=customers_test;UID=fixture_read;PWD=unused;ApplicationIntent=ReadOnly";
        Assert.NotEmpty(new ServiceCollection().AddCustomersModule(configuration));
    }

    [Fact]
    public void Bootstrapper_resolves_query_ports_endpoints_and_both_inbox_handlers_with_existing_lifetimes()
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=test;User ID=fixture_read;Password=unused",
            ["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true"
        };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<InsertOutboxMessagesInterceptor>();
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
        Assert.Same(executor, first.ServiceProvider.GetRequiredService<IReadTransactionExecutor<CustomersQueryModule>>());
        Assert.NotSame(executor, second.ServiceProvider.GetRequiredService<IReadTransactionExecutor<CustomersQueryModule>>());
        Assert.Null(first.ServiceProvider.GetService<IReadTransactionExecutor<CustomersWriteModule>>());
        Type lease = Assert.Single(InfrastructureAssembly.GetTypes(), type => type.Name == "CheckoutStoreLease");
        ParameterInfo dependency = Assert.Single(Assert.Single(lease.GetConstructors()).GetParameters());
        Assert.Equal(typeof(IReadTransactionExecutor<CustomersQueryModule>), dependency.ParameterType);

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
            Assert.Equal(PresentationAssembly, handler.GetType().Assembly);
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
