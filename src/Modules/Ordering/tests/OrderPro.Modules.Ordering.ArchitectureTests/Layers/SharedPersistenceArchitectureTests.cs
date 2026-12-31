using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.ArchitectureTests.Abstractions;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.ArchitectureTests.Layers;

public sealed class SharedPersistenceArchitectureTests : BaseTest
{
    [Fact]
    public void Ordering_context_has_no_explicit_sets_and_shared_unit_of_work_owns_saves()
    {
        Assert.True(typeof(ModuleDbContext).IsAssignableFrom(typeof(OrderingDbContext)));
        Assert.DoesNotContain(typeof(OrderingDbContext).GetProperties(), property =>
            property.DeclaringType == typeof(OrderingDbContext)
            && property.PropertyType.IsGenericType
            && property.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>));
        Type owner = Assert.Single(InfrastructureAssembly.GetTypes(), type => type.Name == "OrderingUnitOfWork");
        Assert.True(typeof(EfUnitOfWork<OrderingDbContext>).IsAssignableFrom(owner));
    }

    [Fact]
    public void Domain_command_contracts_and_implementations_use_shared_generic_repository()
    {
        Type[] contracts = DomainAssembly.GetTypes().Where(type => type.IsInterface && type.Name.EndsWith("CommandRepository", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(contracts);
        foreach (Type contract in contracts)
        {
            Assert.Contains(contract.GetInterfaces(), parent => parent.IsGenericType
                && parent.GetGenericTypeDefinition() == typeof(IGenericCommandRepository<,>));
            Type implementation = Assert.Single(InfrastructureAssembly.GetTypes(), type => !type.IsAbstract && type.IsClass && contract.IsAssignableFrom(type));
            Assert.NotNull(implementation.BaseType);
            Assert.Equal(typeof(GenericCommandRepository<,,>), implementation.BaseType.GetGenericTypeDefinition());
        }
    }

    [Fact]
    public void Application_has_no_direct_database_provider_and_queries_have_typed_shared_ports()
    {
        Assert.DoesNotContain(ApplicationAssembly.GetReferencedAssemblies(), reference =>
            reference.Name is "Dapper" or "Microsoft.EntityFrameworkCore" or "Microsoft.Data.SqlClient" or "System.Data.Common");
        Type[] ports = ApplicationAssembly.GetTypes().Where(type => type.IsInterface && typeof(IQueryRepository).IsAssignableFrom(type)).ToArray();
        Assert.NotEmpty(ports);
        foreach (Type port in ports)
        {
            Assert.Single(InfrastructureAssembly.GetTypes(), type => type.IsClass && !type.IsAbstract && port.IsAssignableFrom(type));
        }
        Assert.DoesNotContain(InfrastructureAssembly.GetReferencedAssemblies(), reference => reference.Name == PresentationAssembly.GetName().Name);
    }
    [Fact]
    public void Public_api_contracts_are_separated_and_legacy_bridge_has_no_own_operations()
    {
        Assert.Empty(typeof(OrderPro.Modules.Ordering.PublicApi.IOrderingApi).GetMethods());
        Assert.Equal(3, typeof(OrderPro.Modules.Ordering.PublicApi.IOrderingMethodsApi).GetMethods().Length);
        Assert.Equal(3, typeof(OrderPro.Modules.Ordering.PublicApi.IOrderingFulfillmentLookupApi).GetMethods().Length);
        Assert.Single(typeof(OrderPro.Modules.Ordering.PublicApi.IOrderingVisitOrdersApi).GetMethods());
        Type implementation = Assert.Single(ApplicationAssembly.GetTypes(), type => type.Name == "OrderingApi");
        Assert.True(typeof(OrderPro.Modules.Ordering.PublicApi.IOrderingMethodsApi).IsAssignableFrom(implementation));
        Assert.True(typeof(OrderPro.Modules.Ordering.PublicApi.IOrderingFulfillmentLookupApi).IsAssignableFrom(implementation));
        Assert.True(typeof(OrderPro.Modules.Ordering.PublicApi.IOrderingVisitOrdersApi).IsAssignableFrom(implementation));
    }

    [Fact]
    public void No_legacy_receipt_store_or_routing_operation_repository_is_referenced_by_application()
    {
        Assert.DoesNotContain(DomainAssembly.GetTypes(), type => type.Name == "IRoutingOperationCommandRepository");
        Type[] handlers = ApplicationAssembly.GetTypes().Where(type => type.IsClass && type.Name.EndsWith("CommandHandler", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(handlers);
        Assert.DoesNotContain(handlers.SelectMany(type => type.GetConstructors()).SelectMany(ctor => ctor.GetParameters()), parameter =>
            parameter.ParameterType.Name.Contains("BusinessIdempotencyStore", StringComparison.Ordinal)
            || parameter.ParameterType.Name.Contains("RoutingOperationCommandRepository", StringComparison.Ordinal));
    }

    [Fact]
    public void All_domain_entities_use_the_generic_building_blocks_identity_and_concept_folders()
    {
        Type[] entities = DomainAssembly.GetTypes().Where(type => type.IsClass && !type.IsAbstract && typeof(Entity<Guid>).IsAssignableFrom(type)).ToArray();
        Assert.NotEmpty(entities);
        Assert.DoesNotContain(DomainAssembly.GetTypes(), type => type.BaseType?.Name is "Entity" or "AggregateRoot");
        Assert.Contains(entities, type => type.Name == "Order" && type.BaseType == typeof(AggregateRoot<Guid>));
        Assert.Contains(entities, type => type.Name == "CartItem" && type.BaseType == typeof(Entity<Guid>));
        Assert.All(entities, type => Assert.True(type.BaseType == typeof(AggregateRoot<Guid>) || type.BaseType == typeof(Entity<Guid>), type.FullName));

        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
        {
            root = root.Parent;
        }
        Assert.NotNull(root);
        string module = Path.Combine(root.FullName, "src", "Modules", "Ordering", "src");
        string[] required =
        [
            "OrderPro.Modules.Ordering.Domain/Orders/Aggregate/Order.cs",
            "OrderPro.Modules.Ordering.Application/Orders/Commands/TransitionOrder/TransitionOrderCommandHandler.cs",
            "OrderPro.Modules.Ordering.Infrastructure/Orders/Commands/OrderCommandRepository.cs",
            "OrderPro.Modules.Ordering.Presentation/Orders/Commands/TransitionOrder.cs",
            "OrderPro.Modules.Ordering.Presentation/Orders/Queries/GetOrder.cs",
            "OrderPro.Modules.Ordering.PublicApi/Methods/IOrderingMethodsApi.cs",
            "OrderPro.Modules.Ordering.IntegrationEvents/Orders/OrderSubmittedIntegrationEvent.cs",
            "OrderPro.Modules.Ordering.Bootstrapper/OrderingModule.cs"
        ];
        Assert.All(required, relative => Assert.True(File.Exists(Path.Combine(module, relative)), relative));
        Assert.Contains("orderpro_persistence_idempotency_write_module = OrderPro.Modules.Ordering.Application.Abstractions.Data.OrderingWriteModule",
            File.ReadAllText(Path.Combine(module, "OrderingPersistence.globalconfig")), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_query_repository_uses_the_shared_typed_read_executor()
    {
        Type[] repositories = InfrastructureAssembly.GetTypes().Where(type => type.IsClass && !type.IsAbstract && typeof(IQueryRepository).IsAssignableFrom(type)).ToArray();
        Assert.NotEmpty(repositories);
        Assert.All(repositories, type => Assert.Contains(type.GetConstructors().SelectMany(ctor => ctor.GetParameters()), parameter =>
            parameter.ParameterType.IsGenericType
            && parameter.ParameterType.GetGenericTypeDefinition().Name == "IDapperQueryExecutor`1"
            && parameter.ParameterType.GetGenericArguments()[0].Name == "OrderingQueryModule"));
    }
}
