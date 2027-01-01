using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.BuildingBlocks.Infrastructure.Composition;

/// <summary>Closes the existing typed registrations from one validated module persistence catalog.</summary>
public static class ModulePersistenceRegistration
{
    public static IServiceCollection AddDiscoveredModuleCommandPersistence(this IServiceCollection services,
        Assembly infrastructure, string writeConnectionString, string schema)
    {
        ModulePersistenceTypes types = ModulePersistenceDiscovery.FromInfrastructure(infrastructure);
        Func<IServiceCollection, string, string, IServiceCollection> register =
            Close<Func<IServiceCollection, string, string, IServiceCollection>>(typeof(ModuleCommandPersistenceExtensions),
                nameof(ModuleCommandPersistenceExtensions.AddModuleCommandPersistence), 3, types.Context, types.Contract, types.UnitOfWork);
        register(services, writeConnectionString, schema);

        // Only the seven opted-in policies (or future expressly implemented module policies) register the generic executor.
        if (types.Policy is Type policy)
        {
            Func<IServiceCollection, IServiceCollection> registerPolicy =
                Close<Func<IServiceCollection, IServiceCollection>>(typeof(BusinessIdempotencyRegistration),
                    nameof(BusinessIdempotencyRegistration.AddModuleBusinessIdempotency), 1, types.WriteScope, types.Context, policy);
            registerPolicy(services);
        }

        return services;
    }

    public static IServiceCollection AddDiscoveredModuleReadPersistence(this IServiceCollection services,
        Assembly infrastructure, IConfiguration configuration, string moduleName, string schema,
        string connectionString, IReadOnlyCollection<(string QueryId, string Parameter)>? normalizedSearchParameters = null,
        (string QueryId, string Sql)? readTransactionQuery = null) =>
        services.AddDiscoveredModuleReadPersistence(infrastructure, configuration, moduleName, schema,
            (_, _) => new DbConnectionFactory(connectionString), normalizedSearchParameters, readTransactionQuery);

    public static IServiceCollection AddDiscoveredModuleReadPersistence(this IServiceCollection services,
        Assembly infrastructure, IConfiguration configuration, string moduleName, string schema,
        Func<IServiceProvider, object?, IDbConnectionFactory> readConnectionFactory,
        IReadOnlyCollection<(string QueryId, string Parameter)>? normalizedSearchParameters = null,
        (string QueryId, string Sql)? readTransactionQuery = null)
    {
        ModulePersistenceTypes types = ModulePersistenceDiscovery.FromInfrastructure(infrastructure);
        if (!string.Equals(types.Module, moduleName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Read persistence for {moduleName} cannot use the scope of {types.Module}.");
        }

        if (services.Any(descriptor => descriptor.ServiceType == typeof(IDbConnectionFactory)
            && Equals(descriptor.ServiceKey, types.ReadScope)))
        {
            throw new InvalidOperationException($"Read connection is already registered for {moduleName}.");
        }

        services.AddKeyedScoped<IDbConnectionFactory>(types.ReadScope, readConnectionFactory);
        Func<IServiceCollection, IConfiguration, string, string, bool,
            IReadOnlyCollection<(string QueryId, string Parameter)>, bool, IDbConnectionFactory?, bool,
            (string QueryId, string Sql)?, IServiceCollection> register =
            Close<Func<IServiceCollection, IConfiguration, string, string, bool,
                IReadOnlyCollection<(string QueryId, string Parameter)>, bool, IDbConnectionFactory?, bool,
                (string QueryId, string Sql)?, IServiceCollection>>(typeof(ModuleQueryPersistenceExtensions),
                nameof(ModuleQueryPersistenceExtensions.AddModuleReadPersistence), 10, types.ReadScope);
        return register(services, configuration, moduleName, schema, true, normalizedSearchParameters ?? [],
            true, null, true, readTransactionQuery);
    }

    public static IServiceCollection AddDiscoveredModuleWriteConnection(this IServiceCollection services,
        Assembly infrastructure, string writeConnectionString)
    {
        ModulePersistenceTypes types = ModulePersistenceDiscovery.FromInfrastructure(infrastructure);
        return services.AddKeyedScoped<IDbConnectionFactory>(types.WriteScope, (_, _) => new DbConnectionFactory(writeConnectionString));
    }

    public static void AddDiscoveredModuleMessaging(this IServiceCollection services, Assembly infrastructure,
        ModuleMessagingRoutes routes, ModuleMessagingOptions settings, bool startWorkers = true)
    {
        ModulePersistenceTypes types = ModulePersistenceDiscovery.FromInfrastructure(infrastructure);
        ValidateOwner(types, routes.Module);
        Action<IServiceCollection, ModuleMessagingRoutes, ModuleMessagingOptions, Assembly?, bool, bool, bool> register =
            Close<Action<IServiceCollection, ModuleMessagingRoutes, ModuleMessagingOptions, Assembly?, bool, bool, bool>>(
                typeof(ModuleMessagingRegistration), nameof(ModuleMessagingRegistration.AddModuleMessaging), 7,
                types.WriteScope, types.Context, types.Contract);
        register(services, routes, settings, null, startWorkers, true, true);
    }

    public static IServiceCollection AddDiscoveredModuleQuartzJobs(this IServiceCollection services, Assembly infrastructure)
    {
        ModulePersistenceTypes types = ModulePersistenceDiscovery.FromInfrastructure(infrastructure);
        return Close<Func<IServiceCollection, IServiceCollection>>(typeof(ModuleQuartzRegistration),
            nameof(ModuleQuartzRegistration.AddModuleQuartzJobs), 1, types.Context)(services);
    }

    public static void AddDiscoveredModuleEnvelopeConsumer(this IRegistrationConfigurator registration, Assembly infrastructure,
        string module, ModuleMessagingOptions? settings = null)
    {
        ModulePersistenceTypes types = ModulePersistenceDiscovery.FromInfrastructure(infrastructure);
        ValidateOwner(types, module);
        Close<Action<IRegistrationConfigurator, string, ModuleMessagingOptions?>>(typeof(ModuleMessagingRegistration),
            nameof(ModuleMessagingRegistration.AddModuleEnvelopeConsumer), 3, types.Context, types.Contract)(registration, module, settings);
    }

    public static void AddDiscoveredModuleContractConsumers(this IRegistrationConfigurator registration, Assembly infrastructure,
        string instanceId)
    {
        ModulePersistenceTypes types = ModulePersistenceDiscovery.FromInfrastructure(infrastructure);
        Close<Action<IRegistrationConfigurator, string>>(typeof(ModuleIntegrationEventRegistration),
            nameof(ModuleIntegrationEventRegistration.AddDiscoveredModuleContractConsumers), 2, types.Context, types.Contract)(registration, instanceId);
    }

    private static void ValidateOwner(ModulePersistenceTypes types, string module)
    {
        if (!string.Equals(types.Module, module, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Messaging for {module} cannot use persistence from {types.Module}.");
        }
    }

    private static TDelegate Close<TDelegate>(Type registration, string method, int parameters, params Type[] arguments)
        where TDelegate : Delegate =>
        registration.GetMethods().Single(candidate => candidate.Name == method && candidate.IsGenericMethodDefinition
                && candidate.GetGenericArguments().Length == arguments.Length && candidate.GetParameters().Length == parameters)
            .MakeGenericMethod(arguments).CreateDelegate<TDelegate>();
}
