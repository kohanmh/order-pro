using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace OrderPro.BuildingBlocks.Application.Composition;

public static class ModulePublicApiRegistration
{
    /// <summary>Discovers opted-in implementations in the owning module layer only.</summary>
    public static IServiceCollection AddModulePublicApis(this IServiceCollection services, Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assembly);
        string name = assembly.GetName().Name!;
        string suffix = name.EndsWith(".Application", StringComparison.Ordinal) ? ".Application" : ".Infrastructure";
        if (name.EndsWith(".Bootstrapper", StringComparison.Ordinal))
        {
            suffix = ".Bootstrapper";
        }
        string owner = name.EndsWith(suffix, StringComparison.Ordinal) ? name[..^suffix.Length] : string.Empty;
        if (!owner.StartsWith("OrderPro.Modules.", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("PublicApi discovery requires an owning module Application, Infrastructure or Bootstrapper assembly.");
        }

        Dictionary<Type, Registration> registrations = [];
        foreach (TypeInfo implementation in assembly.DefinedTypes.OrderBy(type => type.FullName, StringComparer.Ordinal))
        {
            ModulePublicApiAttribute[] exports = [.. implementation.GetCustomAttributes<ModulePublicApiAttribute>()];
            Type[] factories = [.. implementation.GetInterfaces().Where(type =>
                type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IModulePublicApiFactory<>))];
            if (exports.Length == 0 && factories.Length == 0)
            {
                continue;
            }

            if (!implementation.IsClass || implementation.IsAbstract || implementation.ContainsGenericParameters)
            {
                throw new InvalidOperationException($"Invalid PublicApi implementation {implementation.FullName}.");
            }

            foreach (ModulePublicApiAttribute export in exports)
            {
                if (suffix == ".Bootstrapper")
                {
                    throw new InvalidOperationException("Bootstrapper may discover explicit PublicApi factories only.");
                }
                Add(export.Contract, implementation, export.AliasOf, null);
            }

            foreach (Type factory in factories)
            {
                Type contract = factory.GenericTypeArguments[0];
                MethodInfo method = implementation.GetMethod(nameof(IModulePublicApiFactory<object>.Create),
                    BindingFlags.Public | BindingFlags.Static, [typeof(IServiceProvider)])
                    ?? throw new InvalidOperationException($"PublicApi factory {implementation.FullName} requires a public static Create method.");
                if (!contract.IsAssignableFrom(method.ReturnType))
                {
                    throw new InvalidOperationException($"PublicApi factory {implementation.FullName} must return {contract.FullName}.");
                }
                Func<IServiceProvider, object> creator = method.CreateDelegate<Func<IServiceProvider, object>>();
                Add(contract, implementation, null, creator);
            }
        }

        // Validate the entire plan before modifying DI.
        foreach ((Type contract, Registration registration) in registrations)
        {
            if (registration.AliasOf is Type alias
                && (!registrations.TryGetValue(alias, out Registration? target)
                    || target.Implementation != registration.Implementation || target.AliasOf is not null))
            {
                throw new InvalidOperationException($"PublicApi alias {contract.FullName} must point to a primary registration of the same implementation.");
            }

            if (contract == registration.Implementation
                && !registrations.Values.Any(candidate => candidate.AliasOf == contract))
            {
                throw new InvalidOperationException($"Concrete PublicApi registration {contract.FullName} must be an alias anchor.");
            }

            if (services.Any(descriptor => !descriptor.IsKeyedService && descriptor.ServiceType == contract))
            {
                throw new InvalidOperationException($"PublicApi service {contract.FullName} is already registered.");
            }
        }

        foreach ((Type contract, Registration registration) in registrations)
        {
            if (registration.AliasOf is Type alias)
            {
                services.AddScoped(contract, provider => provider.GetRequiredService(alias));
            }
            else if (registration.Factory is not null)
            {
                services.AddScoped(contract, registration.Factory);
            }
            else
            {
                services.AddScoped(contract, registration.Implementation);
            }
        }

        return services;

        void Add(Type contract, Type implementation, Type? aliasOf, Func<IServiceProvider, object>? factory)
        {
            bool ownedContract = contract.IsInterface && contract.IsPublic
                && contract.Assembly.GetName().Name == owner + ".PublicApi";
            bool concreteAnchor = contract == implementation && aliasOf is null && factory is null;
            if ((!ownedContract && !concreteAnchor) || (factory is null && !contract.IsAssignableFrom(implementation))
                || !registrations.TryAdd(contract, new Registration(implementation, aliasOf, factory)))
            {
                throw new InvalidOperationException($"Invalid or duplicate PublicApi export {contract.FullName} on {implementation.FullName}.");
            }
        }
    }

    private sealed record Registration(Type Implementation, Type? AliasOf, Func<IServiceProvider, object>? Factory);
}
