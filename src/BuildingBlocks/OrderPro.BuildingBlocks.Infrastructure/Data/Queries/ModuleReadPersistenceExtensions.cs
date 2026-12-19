using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

public static class ModuleReadPersistenceExtensions
{
    public static IServiceCollection AddModuleReadPersistence<TModule>(
        this IServiceCollection services,
        IConfiguration configuration,
        string moduleName,
        string schema,
        Assembly repositoryAssembly,
        bool scanRepositories = true)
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
            throw new InvalidOperationException("Read repository scanning requires the owning Infrastructure assembly.");
        }

        string applicationName = infrastructureName[..^".Infrastructure".Length] + ".Application";
        IConfigurationSection section = configuration.GetSection($"{moduleName}:ReadPersistence");
        int timeout = section.GetValue("CommandTimeoutSeconds", 30);
        int slowQuery = section.GetValue("SlowQueryMilliseconds", 500);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(slowQuery, 1);

        string? dedicatedConnection = configuration.GetConnectionString($"{moduleName}ReadDatabase");
        var options = new ModuleReadOptions<TModule>(moduleName, schema, timeout, slowQuery,
            string.IsNullOrWhiteSpace(dedicatedConnection) ? null : new DbConnectionFactory(dedicatedConnection));
        var registrations = new Dictionary<Type, Type>();
        IEnumerable<TypeInfo> candidates = scanRepositories ? repositoryAssembly.DefinedTypes : [];
        foreach (Type implementation in candidates.Where(type => type.IsClass && !type.IsAbstract
                     && !type.ContainsGenericParameters && typeof(IReadRepository).IsAssignableFrom(type)))
        {
            foreach (Type contract in implementation.GetInterfaces().Where(type => type != typeof(IReadRepository)
                         && typeof(IReadRepository).IsAssignableFrom(type)))
            {
                if (!string.Equals(contract.Assembly.GetName().Name, applicationName, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"Read repository contract {contract} must belong to {applicationName}.");
                }

                if (!registrations.TryAdd(contract, implementation)
                    || services.Any(descriptor => descriptor.ServiceType == contract))
                {
                    throw new InvalidOperationException($"Multiple registrations for read repository {contract}.");
                }
            }
        }

        if (services.Any(descriptor => descriptor.ServiceType == typeof(IDapperReadExecutor<TModule>)))
        {
            throw new InvalidOperationException($"Read persistence is already registered for {moduleName}.");
        }

        services.AddSingleton(options);
        services.AddScoped<IDapperReadExecutor<TModule>, DapperReadExecutor<TModule>>();
        foreach ((Type contract, Type implementation) in registrations)
        {
            services.AddScoped(contract, implementation);
        }

        return services;
    }
}
