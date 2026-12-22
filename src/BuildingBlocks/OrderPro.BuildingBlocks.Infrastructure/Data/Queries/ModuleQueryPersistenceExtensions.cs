using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

public static class ModuleQueryPersistenceExtensions
{
    public static IServiceCollection AddModuleReadPersistence<TModule>(
        this IServiceCollection services,
        IConfiguration configuration,
        string moduleName,
        string schema,
        Assembly repositoryAssembly,
        bool scanRepositories = true) =>
        services.AddModuleReadPersistence<TModule>(configuration, moduleName, schema, repositoryAssembly,
            scanRepositories, primaryConnectionName: null, normalizedSearchParameters: []);

    public static IServiceCollection AddModuleReadPersistence<TModule>(
        this IServiceCollection services,
        IConfiguration configuration,
        string moduleName,
        string schema,
        Assembly repositoryAssembly,
        bool scanRepositories,
        string? primaryConnectionName,
        IReadOnlyCollection<(string QueryId, string Parameter)> normalizedSearchParameters,
        bool requireDedicatedConnection = false,
        IReadOnlyCollection<string>? primaryQueries = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleName);
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        if (typeof(TModule).Assembly != repositoryAssembly)
        {
            throw new InvalidOperationException("The read module marker must be in the repository assembly.");
        }

        string infrastructureName = repositoryAssembly.GetName().Name!;
        if (!infrastructureName.EndsWith(".Infrastructure", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Query repository scanning requires the owning Infrastructure assembly.");
        }

        string applicationName = infrastructureName[..^".Infrastructure".Length] + ".Application";
        IConfigurationSection section = configuration.GetSection($"{moduleName}:ReadPersistence");
        int timeout = section.GetValue("CommandTimeoutSeconds", 30);
        int slowQuery = section.GetValue("SlowQueryMilliseconds", 500);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(slowQuery, 1);

        string? dedicatedConnection = configuration.GetConnectionString($"{moduleName}ReadDatabase");
        string? primaryConnection = primaryConnectionName is null ? null : configuration.GetConnectionString(primaryConnectionName);
        var options = new ModuleQueryOptions<TModule>(moduleName, schema, timeout, slowQuery,
            string.IsNullOrWhiteSpace(dedicatedConnection) ? null : new DbConnectionFactory(dedicatedConnection))
        {
            PrimaryConnectionFactory = string.IsNullOrWhiteSpace(primaryConnection) ? null : new DbConnectionFactory(primaryConnection),
            RequireDedicatedConnection = requireDedicatedConnection,
            PrimaryQueries = (primaryQueries ?? []).ToHashSet(StringComparer.Ordinal),
            NormalizedSearchParameters = normalizedSearchParameters.ToHashSet()
        };
        var registrations = new Dictionary<Type, Type>();
        IEnumerable<TypeInfo> candidates = scanRepositories ? repositoryAssembly.DefinedTypes : [];
        foreach (Type implementation in candidates.Where(type => type.IsClass && !type.IsAbstract
                     && !type.ContainsGenericParameters && typeof(IQueryRepository).IsAssignableFrom(type)))
        {
            foreach (Type contract in implementation.GetInterfaces().Where(type => type != typeof(IQueryRepository)
                         && typeof(IQueryRepository).IsAssignableFrom(type)))
            {
                if (!string.Equals(contract.Assembly.GetName().Name, applicationName, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"Query repository contract {contract} must belong to {applicationName}.");
                }

                if (!registrations.TryAdd(contract, implementation)
                    || services.Any(descriptor => descriptor.ServiceType == contract))
                {
                    throw new InvalidOperationException($"Multiple registrations for query repository {contract}.");
                }
            }
        }

        if (services.Any(descriptor => descriptor.ServiceType == typeof(IDapperQueryExecutor<TModule>)))
        {
            throw new InvalidOperationException($"Read persistence is already registered for {moduleName}.");
        }

        services.AddSingleton(options);
        services.AddScoped<IDapperQueryExecutor<TModule>, DapperQueryExecutor<TModule>>();
        foreach ((Type contract, Type implementation) in registrations)
        {
            services.AddScoped(contract, implementation);
        }

        return services;
    }
}
