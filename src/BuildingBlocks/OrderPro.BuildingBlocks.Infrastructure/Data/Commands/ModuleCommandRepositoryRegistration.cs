using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

public static class ModuleCommandRepositoryRegistration
{
    /// <summary>
    /// Discovers the owning module's command repositories after command persistence is configured.
    /// Registers only module-owned contracts backed by the module's GenericCommandRepository.
    /// </summary>
    public static IServiceCollection AddModuleCommandRepositories<TDbContext>(this IServiceCollection services)
        where TDbContext : ModuleDbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        Type context = typeof(TDbContext);
        string infrastructureName = context.Assembly.GetName().Name!;
        const string suffix = ".Infrastructure";
        if (!infrastructureName.EndsWith(suffix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Command repository discovery requires the owning Infrastructure assembly.");
        }

        string moduleName = infrastructureName[..^suffix.Length];
        string domainName = moduleName + ".Domain";
        string applicationName = moduleName + ".Application";
        if (services.Count(service => service.ServiceType == typeof(CommandRepositoryContext<TDbContext>)
                && service.Lifetime == ServiceLifetime.Scoped && !service.IsKeyedService) != 1)
        {
            throw new InvalidOperationException("Register the owning module command persistence first.");
        }

        List<RepositoryRegistration> registrations = [];
        HashSet<Type> serviceTypes = [];
        foreach (Type implementation in context.Assembly.DefinedTypes.Where(type => type.IsClass
                     && !type.IsAbstract && !type.ContainsGenericParameters))
        {
            Type? parent = GenericRepositoryBase(implementation);
            Type[] interfaces = implementation.GetInterfaces();
            Type[] commandContracts = [.. interfaces.Where(IsCommandContract)];

            if (parent is null)
            {
                if (commandContracts.Any(OwnsContract))
                {
                    throw new InvalidOperationException($"Command repository {implementation} must derive from GenericCommandRepository.");
                }

                continue;
            }

            Type[] arguments = parent.GetGenericArguments();
            if (arguments[2] != context || arguments[0].Assembly.GetName().Name != domainName)
            {
                throw new InvalidOperationException($"Repository {implementation} must use an entity and DbContext from {moduleName}.");
            }

            if (commandContracts.Any(contract => !OwnsContract(contract)))
            {
                throw new InvalidOperationException($"Repository {implementation} has a foreign command repository contract.");
            }

            // Includes specialized module-owned ports (e.g. transactional route planning)
            // without relying on names or exposing the framework's generic interface itself.
            Type[] contracts = [.. interfaces.Where(OwnsContract)];
            if (contracts.Length == 0 || contracts.Any(contract => typeof(IQueryRepository).IsAssignableFrom(contract)))
            {
                throw new InvalidOperationException($"Repository {implementation} must implement module-owned command ports, not query repositories.");
            }

            Type standard = typeof(IGenericCommandRepository<,>).MakeGenericType(arguments[0], arguments[1]);
            if (contracts.SelectMany(contract => contract.GetInterfaces()).Any(contract => IsGenericContract(contract) && contract != standard))
            {
                throw new InvalidOperationException($"Repository {implementation} exposes a mismatched generic command contract.");
            }

            bool registerSelf = contracts.Length > 1 || implementation.IsDefined(typeof(RegisterCommandRepositoryAsSelfAttribute), inherit: false);
            foreach (Type contract in contracts)
            {
                ValidateUnique(contract);
            }

            if (registerSelf)
            {
                ValidateUnique(implementation);
            }

            registrations.Add(new(implementation, contracts, registerSelf));
        }

        foreach (RepositoryRegistration registration in registrations.OrderBy(item => item.Implementation.FullName, StringComparer.Ordinal))
        {
            if (registration.RegisterSelf)
            {
                services.AddScoped(registration.Implementation);
            }

            foreach (Type contract in registration.Contracts.OrderBy(type => type.FullName, StringComparer.Ordinal))
            {
                if (registration.RegisterSelf)
                {
                    // Multiple contracts must resolve the same scoped adapter.
                    services.AddScoped(contract, provider => provider.GetRequiredService(registration.Implementation));
                }
                else
                {
                    services.AddScoped(contract, registration.Implementation);
                }
            }
        }

        return services;

        bool OwnsContract(Type type) => type.Assembly.GetName().Name is string name
            && (name == domainName || name == applicationName);

        void ValidateUnique(Type serviceType)
        {
            if (!serviceTypes.Add(serviceType) || services.Any(service => service.ServiceType == serviceType))
            {
                throw new InvalidOperationException($"Multiple registrations for command repository {serviceType}.");
            }
        }
    }

    private static Type? GenericRepositoryBase(Type implementation)
    {
        for (Type? current = implementation.BaseType; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(GenericCommandRepository<,,>))
            {
                return current;
            }
        }

        return null;
    }

    private static bool IsGenericContract(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IGenericCommandRepository<,>);

    private static bool IsCommandContract(Type type) => !IsGenericContract(type)
        && (type.Name.EndsWith("CommandRepository", StringComparison.Ordinal)
            || type.GetInterfaces().Any(IsGenericContract));

    private sealed record RepositoryRegistration(Type Implementation, Type[] Contracts, bool RegisterSelf);
}