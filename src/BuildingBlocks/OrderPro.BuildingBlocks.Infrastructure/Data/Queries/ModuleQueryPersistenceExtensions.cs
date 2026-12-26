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
            scanRepositories, normalizedSearchParameters: []);

    public static IServiceCollection AddModuleReadPersistence<TModule>(
        this IServiceCollection services,
        IConfiguration configuration,
        string moduleName,
        string schema,
        Assembly repositoryAssembly,
        bool scanRepositories,
        IReadOnlyCollection<(string QueryId, string Parameter)> normalizedSearchParameters,
        bool enforceSchemaOwnership = false,
        IDbConnectionFactory? readConnections = null,
        bool useKeyedReadConnection = false,
        (string QueryId, string Sql)? readTransactionQuery = null)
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

        var options = new ModuleQueryOptions<TModule>(moduleName, schema, timeout, slowQuery)
        {
            EnforceSchemaOwnership = enforceSchemaOwnership,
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

        if (readTransactionQuery is { } leaseQuery)
        {
            if (!useKeyedReadConnection || services.Any(descriptor => descriptor.ServiceType == typeof(IReadTransactionExecutor<TModule>)))
            {
                throw new InvalidOperationException($"Read transactions for {moduleName} require a dedicated keyed read connection and a single registration.");
            }

            if (string.IsNullOrWhiteSpace(leaseQuery.QueryId) || !leaseQuery.QueryId.StartsWith(moduleName + ".", StringComparison.Ordinal))
            {
                throw new ArgumentException("Query ID must start with the owning module name.", nameof(readTransactionQuery));
            }

            ReadOnlySqlValidator.Validate(leaseQuery.Sql, schema);
        }

        services.AddSingleton(options);
        services.AddScoped(provider => new DapperQueryExecutor<TModule>(
            useKeyedReadConnection
                ? provider.GetRequiredKeyedService<IDbConnectionFactory>(typeof(TModule))
                : readConnections ?? provider.GetRequiredService<IDbConnectionFactory>(),
            options,
            provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<DapperQueryExecutor<TModule>>>(),
            readTransactionQuery));
        services.AddScoped<IDapperQueryExecutor<TModule>>(provider => provider.GetRequiredService<DapperQueryExecutor<TModule>>());
        if (readTransactionQuery.HasValue)
        {
            services.AddScoped<IReadTransactionExecutor<TModule>>(provider => provider.GetRequiredService<DapperQueryExecutor<TModule>>());
        }

        foreach ((Type contract, Type implementation) in registrations)
        {
            services.AddScoped(contract, implementation);
        }

        return services;
    }
}
