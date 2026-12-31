using OrderPro.BuildingBlocks.Application.Idempotency;
using Microsoft.EntityFrameworkCore;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Mono.Cecil;
using NetArchTest.Rules;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.ArchitectureTests.Abstractions;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.ArchitectureTests.Layers;

public sealed class CommandPersistenceTests : BaseTest
{
    [Theory]
    [InlineData(typeof(ICustomerCommandRepository), typeof(Customer), typeof(Guid))]
    [InlineData(typeof(IStoreCommandRepository), typeof(Store), typeof(Guid))]
    [InlineData(typeof(ICustomerCategoryCommandRepository), typeof(CustomerCategory), typeof(Guid))]
    [InlineData(typeof(IStoreCategoryCommandRepository), typeof(StoreCategory), typeof(Guid))]
    [InlineData(typeof(ICountryCommandRepository), typeof(Country), typeof(int))]
    [InlineData(typeof(IProvinceCommandRepository), typeof(Province), typeof(int))]
    [InlineData(typeof(ICityCommandRepository), typeof(City), typeof(int))]
    public void Aggregate_ports_and_adapters_share_the_command_repository(Type contract, Type aggregate, Type id)
    {
        Type standard = typeof(IGenericCommandRepository<,>).MakeGenericType(aggregate, id);
        Assert.True(standard.IsAssignableFrom(contract));
        Type implementation = Assert.Single(InfrastructureAssembly.GetTypes(), type =>
            !type.IsAbstract && contract.IsAssignableFrom(type));
        Type genericRepository = typeof(GenericCommandRepository<,,>).MakeGenericType(aggregate, id, typeof(CustomersDbContext));
        Assert.Equal(genericRepository, implementation.BaseType);

        using var configuration = new ConfigurationManager { ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=test;User ID=fixture_read;Password=unused", ["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true" };
        ServiceDescriptor registration = Assert.Single(new ServiceCollection().AddCustomersModule(configuration),
            service => service.ServiceType == contract);
        Assert.Equal(ServiceLifetime.Scoped, registration.Lifetime);
        Assert.Equal(implementation, registration.ImplementationType);

        string[] sharedMethods = [.. standard.GetMethods().Select(method => method.Name)];
        Assert.DoesNotContain(contract.GetMethods(), method => sharedMethods.Contains(method.Name));
    }

    [Fact]
    public void Composition_rejects_duplicate_command_repository_registration()
    {
        using var configuration = new ConfigurationManager { ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=test;User ID=fixture_read;Password=unused", ["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true" };
        IServiceCollection services = new ServiceCollection()
            .AddScoped<ICountryCommandRepository>(_ => throw new InvalidOperationException("Unexpected resolution."));
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => services.AddCustomersModule(configuration));
        Assert.Contains(nameof(ICountryCommandRepository), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Entity_command_repositories_use_the_generic_repository_with_the_customers_context()
    {
        Type[] contracts = [.. DomainAssembly.GetTypes().Concat(ApplicationAssembly.GetTypes())
            .Where(type => type.IsInterface && type.Name.EndsWith("Repository", StringComparison.Ordinal)
                && !typeof(IQueryRepository).IsAssignableFrom(type))];
        Assert.Equal(9, contracts.Length);
        string[] sharedMethods = [.. typeof(IGenericCommandRepository<,>).GetMethods().Select(method => method.Name)];
        foreach (Type contract in contracts)
        {
            Type implementation = Assert.Single(InfrastructureAssembly.GetTypes(),
                type => !type.IsAbstract && contract.IsAssignableFrom(type));
            Assert.True(implementation.BaseType is { IsGenericType: true } parent
                && parent.GetGenericTypeDefinition() == typeof(GenericCommandRepository<,,>)
                && parent.GetGenericArguments()[2] == typeof(CustomersDbContext), implementation.FullName);
            Assert.False(typeof(ICommandUnitOfWork).IsAssignableFrom(implementation), implementation.FullName);
            Assert.DoesNotContain(implementation.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly),
                method => sharedMethods.Contains(method.Name));
            Assert.DoesNotContain(implementation.GetConstructors().SelectMany(ctor => ctor.GetParameters()),
                parameter => typeof(ICommandUnitOfWork).IsAssignableFrom(parameter.ParameterType)
                    || (parameter.ParameterType.IsGenericType
                        && parameter.ParameterType.GetGenericTypeDefinition() == typeof(ITransactionExecutor<>)));
        }
    }

    [Fact]
    public void Only_the_customers_adapter_implements_the_module_unit_of_work()
    {
        Assert.False(typeof(ICommandUnitOfWork).IsAssignableFrom(typeof(CustomersDbContext)));
        Type adapter = Assert.Single(InfrastructureAssembly.GetTypes(), type =>
            !type.IsAbstract && typeof(ICustomersUnitOfWork).IsAssignableFrom(type));
        Assert.Equal(typeof(EfUnitOfWork<CustomersDbContext>), adapter.BaseType);
        Assert.Equal(typeof(CustomersDbContext), Assert.Single(adapter.GetConstructors()).GetParameters()[0].ParameterType);
        Assert.Empty(adapter.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
        Assert.Equal("OrderPro.Modules.Customers.Application.Abstractions.Data", typeof(ICustomersUnitOfWork).Namespace);
        Assert.Equal(typeof(ICustomersUnitOfWork).Namespace, typeof(CustomersWriteModule).Namespace);
        Assert.NotNull(ApplicationAssembly.GetType("OrderPro.Modules.Customers.Application.Abstractions.Data.CustomerWriteErrors"));
        Assert.NotNull(ApplicationAssembly.GetType("OrderPro.Modules.Customers.Application.Abstractions.Idempotency.CustomersIdempotencyPolicy"));
        Assert.DoesNotContain(ApplicationAssembly.GetTypes(), type => type.Namespace == "OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency");
        Assert.DoesNotContain(ApplicationAssembly.GetTypes(), type => type.Namespace == "OrderPro.Modules.Customers.Application.Customers.Commands.Persistence");
        Assert.Empty(typeof(ICustomersUnitOfWork).GetMethods());
    }

    [Fact]
    public void Customers_application_has_no_ef_or_sql_client_dependency()
    {
        Types.InAssembly(ApplicationAssembly).Should()
            .NotHaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Microsoft.Data.SqlClient")
            .GetResult().ShouldBeSuccessful();
    }

    [Fact]
    public void Repositories_cannot_save_flush_the_tracker_or_manage_transactions()
    {
        using var assembly = AssemblyDefinition.ReadAssembly(InfrastructureAssembly.Location);
        TypeDefinition[] repositories = [.. assembly.MainModule.Types
            .Where(type => type.Name.EndsWith("Repository", StringComparison.Ordinal))];
        Assert.NotEmpty(repositories);
        using var shared = AssemblyDefinition.ReadAssembly(typeof(GenericCommandRepository<,,>).Assembly.Location);
        TypeDefinition generic = shared.MainModule.GetType(typeof(GenericCommandRepository<,,>).FullName!);
        Assert.DoesNotContain(repositories.SelectMany(GetCalls), method =>
            method.Name is "get_Database" or "get_ChangeTracker"
            || IsPersistenceOperation(method));
        Assert.DoesNotContain(GetCalls(generic), IsPersistenceOperation);
        TypeDefinition publisher = shared.MainModule.GetType(typeof(ModuleOutboxPublisher<,>).FullName!);
        Assert.DoesNotContain(GetCalls(publisher), IsPersistenceOperation);
        Type closedRepository = typeof(GenericCommandRepository<Customer, Guid, CustomersDbContext>);
        const BindingFlags members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        Assert.DoesNotContain(closedRepository.GetFields(members),
            field => !field.IsPrivate && typeof(DbContext).IsAssignableFrom(field.FieldType));
        Assert.DoesNotContain(closedRepository.GetMethods(members),
            method => !method.IsPrivate && (typeof(DbContext).IsAssignableFrom(method.ReturnType)
                || typeof(IQueryable).IsAssignableFrom(method.ReturnType)));
    }

    [Fact]
    public void Transaction_executor_delegates_the_only_save_to_the_unit_of_work()
    {
        Type executor = typeof(EfTransactionExecutor<,>);
        using var shared = AssemblyDefinition.ReadAssembly(executor.Assembly.Location);
        MethodReference save = Assert.Single(GetCalls(shared.MainModule.GetType(executor.FullName!)),
            call => call.Name is "SaveChanges" or "SaveChangesAsync");
        Assert.Equal(typeof(ICommandUnitOfWork).FullName, save.DeclaringType.FullName);
    }

    [Fact]
    public void Persistent_handlers_save_through_the_customers_unit_of_work()
    {
        using var assembly = AssemblyDefinition.ReadAssembly(ApplicationAssembly.Location);
        Type[] handlers = [.. ApplicationAssembly.GetTypes().Where(type => !type.IsAbstract && type.GetInterfaces()
            .Any(i => i.IsGenericType && (i.GetGenericTypeDefinition() == typeof(ICommandHandler<>)
                || i.GetGenericTypeDefinition() == typeof(ICommandHandler<,>))))];
        Assert.NotEmpty(handlers);
        foreach (Type handler in handlers)
        {
            MethodReference[] calls = [.. GetCalls(assembly.MainModule.GetType(handler.FullName!))];
            Assert.DoesNotContain(calls, call => (call.Name is "SaveChanges" or "SaveChangesAsync")
                && call.DeclaringType.FullName != typeof(ICommandUnitOfWork).FullName);
            if (handler.FullName == "OrderPro.Modules.Customers.Application.Stores.Commands.InquireMyStorePostalCode.InquireMyStorePostalCodeCommandHandler")
            {
                continue; // Only the expiring postal inquiry cache is updated.
            }

            Assert.Contains(handler.GetConstructors().Single().GetParameters(),
                parameter => parameter.ParameterType == typeof(ICustomersUnitOfWork));
            bool savesThroughUnitOfWork = calls.Any(call =>
                (call.DeclaringType.FullName == typeof(ICommandUnitOfWork).FullName && call.Name == "SaveChangesAsync")
                || (call.Name == "SaveWithConcurrencyAsync" && call.Parameters[0].ParameterType.FullName == typeof(ICustomersUnitOfWork).FullName));
            bool savesThroughTransaction = calls.Any(call =>
                call.Name == "ExecuteAsync" && call.DeclaringType is GenericInstanceType executor
                    && executor.ElementType.FullName == typeof(ITransactionExecutor<>).FullName
                    && executor.GenericArguments.Single().FullName == typeof(ICustomersUnitOfWork).FullName);
            Assert.True(savesThroughUnitOfWork ^ savesThroughTransaction, handler.FullName);
        }
    }

    [Fact]
    public async Task All_write_adapters_share_the_context_of_their_scope()
    {
        using var configuration = new ConfigurationManager { ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=test;User ID=fixture_read;Password=unused", ["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true" };
        IServiceCollection services = new ServiceCollection().AddSingleton<InsertOutboxMessagesInterceptor>().AddCustomersModule(configuration);
        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope first = provider.CreateScope();
        using IServiceScope second = provider.CreateScope();
        CustomersDbContext context = first.ServiceProvider.GetRequiredService<CustomersDbContext>();
        Assert.NotSame(context, second.ServiceProvider.GetRequiredService<CustomersDbContext>());
        Type[] adapters = [.. InfrastructureAssembly.GetTypes().Where(t => !t.IsAbstract
            && ((t.Name.EndsWith("Repository", StringComparison.Ordinal) && !typeof(IQueryRepository).IsAssignableFrom(t))
                || typeof(ICustomersUnitOfWork).IsAssignableFrom(t)))];
        Assert.NotEmpty(adapters);
        foreach (Type type in adapters)
        {
            ServiceDescriptor service = Assert.Single(services, d => !d.IsKeyedService && d.ImplementationType == type);
            Assert.Equal(ServiceLifetime.Scoped, service.Lifetime);
            object adapter = first.ServiceProvider.GetRequiredService(service.ServiceType);
            Assert.NotSame(adapter, second.ServiceProvider.GetRequiredService(service.ServiceType));
            var contexts = new List<object?>();
            for (Type? current = type; current is not null; current = current.BaseType)
            {
                contexts.AddRange(current.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)
                    .Where(field => typeof(DbContext).IsAssignableFrom(field.FieldType)).Select(field => field.GetValue(adapter)));
            }

            Assert.Same(context, Assert.Single(contexts));
        }

        ITransactionExecutor<ICustomersUnitOfWork> executor = first.ServiceProvider.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
        Assert.Same(executor, first.ServiceProvider.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>());
        Assert.NotSame(executor, second.ServiceProvider.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>());
        IBusinessIdempotency<CustomersWriteModule> idempotency = first.ServiceProvider.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>();
        Assert.IsType<GenericBusinessIdempotency<CustomersWriteModule>>(idempotency);
        Assert.Same(idempotency, first.ServiceProvider.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>());
        Assert.NotSame(idempotency, second.ServiceProvider.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>());
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(
            second.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>(), _ => throw new Xunit.Sdk.XunitException("Unexpected callback."),
            TransactionIsolation.Serializable, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Twelve_idempotent_mutations_use_only_the_shared_executor_and_never_own_raw_reservations()
    {
        using var assembly = AssemblyDefinition.ReadAssembly(ApplicationAssembly.Location);
        Assert.DoesNotContain(assembly.MainModule.GetTypeReferences(), type =>
            type.FullName.StartsWith("OrderPro.BuildingBlocks.Application.Idempotency.IBusinessIdempotencyStore`1", StringComparison.Ordinal)
            || type.FullName.StartsWith("OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified.ModuleIdempotencyStore`1", StringComparison.Ordinal));
        Type[] handlers = [.. ApplicationAssembly.GetTypes().Where(type => !type.IsAbstract && type.GetConstructors()
            .SelectMany(constructor => constructor.GetParameters()).Any(parameter => parameter.ParameterType == typeof(IBusinessIdempotency<CustomersWriteModule>)))];
        Assert.Equal(12, handlers.Length);
        foreach (Type handler in handlers)
        {
            MethodReference[] calls = [.. GetCalls(assembly.MainModule.GetType(handler.FullName!))];
            Assert.Contains(calls, call => call.DeclaringType.FullName == "OrderPro.Modules.Customers.Application.Abstractions.Idempotency.CustomersOperations");
            Assert.DoesNotContain(calls, call => call.DeclaringType.FullName.StartsWith("OrderPro.BuildingBlocks.Application.Idempotency.BusinessIdempotencyFingerprint", StringComparison.Ordinal)
                || call.DeclaringType.FullName.StartsWith("OrderPro.BuildingBlocks.Application.Idempotency.IdempotencyStorage", StringComparison.Ordinal)
                || call.DeclaringType.FullName.StartsWith("OrderPro.BuildingBlocks.Application.Idempotency.IdempotencyExecution`1", StringComparison.Ordinal)
                || call.DeclaringType.FullName.StartsWith("OrderPro.BuildingBlocks.Application.Idempotency.IdempotencyOperation`1", StringComparison.Ordinal));
            Assert.Contains(calls, call =>
                call.DeclaringType is GenericInstanceType executor && executor.ElementType.FullName == typeof(IBusinessIdempotency<>).FullName
                && call.Name == (handler.Name is "ImportCustomersCommandHandler" or "ImportStoresCommandHandler" or "ImportStoreVendorBranchesCommandHandler" ? "ExecuteBatchAsync" : "ExecuteAsync"));
        }
    }

    [Fact]
    public void Every_customers_command_has_an_explicit_idempotency_or_state_guard_classification()
    {
        string[] keyed =
        [
            "AdjustCustomerCredit", "CreateCustomer", "CreateMyStore", "CreateStore", "ImportCustomers", "ImportStores",
            "ImportStoreVendorBranches", "MapStoreVendorBranch", "RegisterUnverifiedCustomer", "SetCustomerCreditLimit",
            "UpdateCustomer", "UpdateStore"
        ];
        string[] serializableNatural =
        [
            "AssignCustomerCategory", "AssignStoreCategories", "CreateCity", "CreateCountry", "CreateCustomerCategory",
            "CreateProvince", "CreateStoreCategory", "RemoveCustomerCategory", "RemoveStoreCategory", "UpdateCity",
            "UpdateCountry", "UpdateCustomerCategory", "UpdateProvince", "UpdateStoreCategory"
        ];
        string[] existingStateOrExternal =
        [
            "CreateRegisteredCustomer", "CreateVendorBranchAccessRequest", "DeactivateMyStore", "DeleteCity", "DeleteCountry",
            "DeleteCustomerCategory", "DeleteCustomer", "DeleteCustomerMembership", "DeleteProvince", "DeleteStoreCategory",
            "GrantCustomerAccess", "GrantCustomerMembership", "GrantStoreAccess", "InquireMyStorePostalCode",
            "RemoveStoreVendorBranch", "RestoreCustomer", "RevokeStoreAccess", "StoreActivation"
        ];
        Type[] handlers = [.. ApplicationAssembly.GetTypes().Where(type => !type.IsAbstract && type.GetInterfaces()
            .Any(i => i.IsGenericType && (i.GetGenericTypeDefinition() == typeof(ICommandHandler<>)
                || i.GetGenericTypeDefinition() == typeof(ICommandHandler<,>))))];
        string[] all = [.. keyed.Concat(serializableNatural).Concat(existingStateOrExternal).Select(name => name + "CommandHandler").Order(StringComparer.Ordinal)];
        Assert.Equal(44, all.Length);
        Assert.Equal(all, handlers.Select(handler => handler.Name).Order(StringComparer.Ordinal));
        Type[] protectedHandlers = [.. handlers.Where(type => type.GetConstructors().Single().GetParameters()
            .Any(parameter => parameter.ParameterType == typeof(IBusinessIdempotency<CustomersWriteModule>)))];
        Assert.Equal(keyed.Select(name => name + "CommandHandler").Order(StringComparer.Ordinal),
            protectedHandlers.Select(type => type.Name).Order(StringComparer.Ordinal));
        foreach (Type handler in handlers.Where(type => serializableNatural.Contains(type.Name.Replace("CommandHandler", "", StringComparison.Ordinal))))
        {
            Assert.Contains(handler.GetConstructors().Single().GetParameters(),
                parameter => parameter.ParameterType == typeof(ITransactionExecutor<ICustomersUnitOfWork>));
        }
    }


    [Fact]
    public void Application_does_not_choose_raw_receipt_versions_or_construct_persistence_evidence()
    {
        using var assembly = AssemblyDefinition.ReadAssembly(ApplicationAssembly.Location);
        Assert.DoesNotContain(assembly.MainModule.GetTypeReferences(), type => type.FullName == typeof(IdempotencyCompletion).FullName || type.FullName == typeof(BusinessIdempotencyRequest).FullName || type.FullName == typeof(BusinessIdempotencyResult).FullName || type.FullName == "OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified.IdempotencyRecord");
        Assert.DoesNotContain(assembly.MainModule.Types.SelectMany(GetCalls), method =>
            method.DeclaringType.FullName == typeof(BusinessIdempotencyResult).FullName && method.Name is "get_ResultVersion" or "set_ResultVersion");
    }

    [Fact]
    public void Executor_exposes_only_operation_definitions_and_typed_execution_or_inspection()
    {
        Type contract = typeof(IBusinessIdempotency<CustomersWriteModule>);
        Assert.All(contract.GetMethods(), method => Assert.True(method.Name is "ExecuteAsync" or "ExecuteBatchAsync" or "InspectAsync" or "InspectBatchAsync" or "ValidateKey" or "ExecuteResourceOrReleaseAsync", method.Name));
        Assert.All(contract.GetMethods().Where(method => method.Name != "ValidateKey"), method =>
        {
            if (method.Name == "ExecuteResourceOrReleaseAsync")
            {
                Assert.Equal(typeof(Task<Result<Guid>>), method.ReturnType);
                Assert.Equal(new[] { typeof(IdempotencyExecution<CustomersWriteModule, Result<Guid>>), typeof(Func<CancellationToken, Task<Result<Guid>>>), typeof(CancellationToken) }, method.GetParameters().Select(parameter => parameter.ParameterType));
                return;
            }
            Assert.True(method.IsGenericMethodDefinition);
            Type operation = method.GetParameters()[0].ParameterType;
            if (method.Name is "InspectBatchAsync" or "ExecuteBatchAsync")
            {
                Assert.Equal(typeof(IReadOnlyList<>), operation.GetGenericTypeDefinition());
                operation = operation.GetGenericArguments()[0];
            }
            if (method.Name == "ExecuteBatchAsync")
            {
                Assert.Equal(typeof(Task), method.ReturnType);
            }
            if (method.Name == "InspectBatchAsync")
            {
                Assert.Equal(typeof(Task<>), method.ReturnType.GetGenericTypeDefinition());
                Type result = method.ReturnType.GetGenericArguments()[0];
                Assert.Equal(typeof(IReadOnlyList<>), result.GetGenericTypeDefinition());
                Type inspection = result.GetGenericArguments()[0];
                Assert.Equal(typeof(IdempotencyInspection<>), inspection.GetGenericTypeDefinition());
                Assert.Equal(method.GetGenericArguments()[0], inspection.GetGenericArguments()[0]);
            }
            Assert.Equal(typeof(IdempotencyExecution<,>), operation.GetGenericTypeDefinition());
            Assert.Equal(typeof(CustomersWriteModule), operation.GetGenericArguments()[0]);
            Assert.Equal(method.GetGenericArguments()[0], operation.GetGenericArguments()[1]);
        });
        Assert.All(typeof(IIdempotencyReservationScope<CustomersWriteModule>).GetMethods().Where(method => method.Name == "ReserveAdditionalAsync"), method =>
            Assert.True(method.GetParameters()[0].ParameterType == typeof(IdempotencyOperation<CustomersWriteModule>) || method.GetParameters()[0].ParameterType == typeof(IdempotencyExecution<CustomersWriteModule, Result>)));
    }

    [Fact]
    public void Only_existing_preflight_handlers_use_prepared_execution_and_none_interpret_receipt_status()
    {
        using var assembly = AssemblyDefinition.ReadAssembly(ApplicationAssembly.Location);
        Type[] handlers = [.. ApplicationAssembly.GetTypes().Where(type => !type.IsAbstract && type.GetConstructors()
            .SelectMany(constructor => constructor.GetParameters()).Any(parameter => parameter.ParameterType == typeof(IBusinessIdempotency<CustomersWriteModule>)))];
        Assert.Equal(12, handlers.Length);
        foreach (Type handler in handlers)
        {
            MethodReference[] calls = [.. GetCalls(assembly.MainModule.GetType(handler.FullName!))];
            if (handler.Name == "ImportStoreVendorBranchesCommandHandler")
            {
                Assert.Single(calls, call => call.Name == "InspectBatchAsync");
                Assert.DoesNotContain(calls, call => call.Name is "InspectAsync" or "AfterFailure");
            }
            else
            {
                Assert.DoesNotContain(calls, call => call.Name is "InspectAsync" or "InspectBatchAsync" or "AfterFailure" &&
                    call.DeclaringType.FullName.Contains("OrderPro.BuildingBlocks.Application.Idempotency", StringComparison.Ordinal));
            }
            bool prepared = calls.OfType<GenericInstanceMethod>().Any(call => call.Name == "ExecuteAsync" && call.GenericArguments.Count == 2 &&
                call.DeclaringType.FullName.Contains("IBusinessIdempotency", StringComparison.Ordinal));
            Assert.Equal(handler.Name is "CreateMyStoreCommandHandler" or "CreateStoreCommandHandler" or "MapStoreVendorBranchCommandHandler" or "UpdateStoreCommandHandler", prepared);
        }
    }

    [Fact]
    public void Vendor_branch_import_uses_only_bulk_vendor_uniqueness_loading()
    {
        using var assembly = AssemblyDefinition.ReadAssembly(ApplicationAssembly.Location);
        Type handler = Assert.Single(ApplicationAssembly.GetTypes(), type => type.Name == "ImportStoreVendorBranchesCommandHandler");
        MethodReference[] calls = [.. GetCalls(assembly.MainModule.GetType(handler.FullName!))];
        Assert.Single(calls, call => call.Name == "ListVendorKeysByStoreIdsAsync");
        Assert.DoesNotContain(calls, call => call.Name is "ListVendorBranchesAsync" or "ExistsStoreVendorBranchAsync" or "GetVendorBranchAsync");
    }
    private static bool IsPersistenceOperation(MethodReference method) =>
        method.Name is "SaveChanges" or "SaveChangesAsync" or "SaveAsync" or "ClearChanges"
            or "BeginTransaction" or "BeginTransactionAsync" or "UseTransaction" or "UseTransactionAsync"
            or "Commit" or "CommitAsync" or "CommitTransaction" or "CommitTransactionAsync"
            or "Rollback" or "RollbackAsync" or "RollbackTransaction" or "RollbackTransactionAsync"
            or "ExecuteUpdate" or "ExecuteUpdateAsync" or "ExecuteDelete" or "ExecuteDeleteAsync"
            or "ExecuteNonQuery" or "ExecuteNonQueryAsync"
        || method.Name.StartsWith("ExecuteSql", StringComparison.Ordinal)
        || (method.DeclaringType.FullName == "Dapper.SqlMapper" && method.Name is "Execute" or "ExecuteAsync")
        || (method.DeclaringType is GenericInstanceType executor
            && executor.ElementType.FullName == typeof(ITransactionExecutor<>).FullName);

    private static IEnumerable<MethodReference> GetCalls(TypeDefinition type) =>
        GetMethods(type).Where(method => method.HasBody).SelectMany(method => method.Body.Instructions)
            .Select(instruction => instruction.Operand).OfType<MethodReference>();

    private static IEnumerable<MethodDefinition> GetMethods(TypeDefinition type) =>
        type.Methods.Concat(type.NestedTypes.SelectMany(GetMethods));
}
