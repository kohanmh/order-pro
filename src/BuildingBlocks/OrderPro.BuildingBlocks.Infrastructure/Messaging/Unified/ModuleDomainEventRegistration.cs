using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

internal static class ModuleDomainEventRegistration
{
    internal static void AddHandlers(IServiceCollection services, ModuleMessagingRoutes routes, Type context, Type unitOfWorkContract)
    {
        if (!unitOfWorkContract.IsInterface || unitOfWorkContract == typeof(ICommandUnitOfWork)
            || !unitOfWorkContract.IsAssignableTo(typeof(ICommandUnitOfWork)))
        {
            throw new InvalidOperationException("Domain event discovery requires a module-owned UnitOfWork contract.");
        }

        // Reuse the contract already supplied to command persistence. It owns the Application layer.
        // Never load unrelated assemblies, infer from a handler name, or require an AssemblyReference class.
        Assembly applicationAssembly = unitOfWorkContract.Assembly;
        string infrastructure = context.Assembly.GetName().Name!;
        const string suffix = ".Infrastructure";
        bool moduleContext = infrastructure.StartsWith("OrderPro.Modules.", StringComparison.Ordinal)
            && infrastructure.EndsWith(suffix, StringComparison.Ordinal);
        bool ownsApplication = moduleContext
            ? applicationAssembly.GetName().Name == infrastructure[..^suffix.Length] + ".Application"
            : applicationAssembly == context.Assembly; // Isolated fixture colocates context and contract.
        if (!ownsApplication)
        {
            throw new InvalidOperationException("Domain event discovery must use the owning module's Application contract.");
        }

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
