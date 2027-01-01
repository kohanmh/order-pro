using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

internal static class ModuleDomainEventRegistration
{
    internal static void AddHandlers(IServiceCollection services, ModuleMessagingRoutes routes, Assembly applicationAssembly)
    {
        // Only the owning module's explicitly supplied Application assembly is eligible.
        // Discover the exact closed interface, not contravariant matches or integration handlers.
        foreach (Type handler in applicationAssembly.GetTypes()
                     .Where(type => type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters)
                     .OrderBy(type => type.FullName, StringComparer.Ordinal))
        {
            Type[] contracts = [.. handler.GetInterfaces()
                .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>))
                .Select(type => type.GenericTypeArguments[0])
                .OrderBy(type => type.FullName, StringComparer.Ordinal)];
            if (contracts.Length == 0)
            {
                continue;
            }

            foreach (Type contract in contracts)
            {
                routes.AddDomainHandler(contract, handler);
            }

            services.TryAddScoped(handler);
        }
    }
}
