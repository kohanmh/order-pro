using System.Reflection;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

public static class ModuleIntegrationEventRegistration
{
    internal sealed record InboundRegistration(Type Handler, IntegrationEventRouteAttribute Route);

    internal static InboundRegistration[] DiscoverInbound(params Assembly[] handlerAssemblies)
    {
        List<InboundRegistration> registrations = [];
        foreach (Type handler in handlerAssemblies.Distinct().SelectMany(assembly => assembly.GetTypes())
                     .Where(type => type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters)
                     .OrderBy(type => type.FullName, StringComparer.Ordinal))
        {
            Type[] contracts = [.. handler.GetInterfaces()
                .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>))
                .Select(type => type.GenericTypeArguments[0])];
            IntegrationEventRouteAttribute[] routes = [.. handler.GetCustomAttributes<IntegrationEventRouteAttribute>()];
            if (contracts.Length == 0 && routes.Length == 0)
            {
                continue;
            }

            if (contracts.Any(contract => !routes.Any(route => route.Contract == contract)))
            {
                throw new InvalidOperationException($"Integration handler {handler.FullName} requires explicit route metadata for every contract.");
            }

            foreach (IntegrationEventRouteAttribute route in routes)
            {
                if (!contracts.Contains(route.Contract) || !route.Contract.IsClass || route.Contract.IsAbstract
                    || route.Contract.ContainsGenericParameters || string.IsNullOrWhiteSpace(route.Endpoint)
                    || route.Endpoint != route.Endpoint.Trim())
                {
                    throw new InvalidOperationException($"Invalid integration route metadata on {handler.FullName}.");
                }

                registrations.Add(new InboundRegistration(handler, route));
            }
        }

        // A closed typed consumer has one endpoint identity, even with multiple versions or handlers.
        foreach (IGrouping<Type, InboundRegistration> group in registrations.GroupBy(item => item.Route.Contract))
        {
            if (group.Select(item => item.Route.Endpoint).Distinct(StringComparer.Ordinal).Count() != 1)
            {
                throw new InvalidOperationException($"Conflicting typed endpoints for {group.Key.FullName}.");
            }
        }

        return [.. registrations];
    }

    internal static void AddHandlers(IServiceCollection services, ModuleMessagingRoutes routes, InboundRegistration[] registrations)
    {
        foreach (InboundRegistration registration in registrations)
        {
            IntegrationEventRouteAttribute route = registration.Route;
            routes.AddInboxHandler(route.Contract, registration.Handler, route.Source, route.HandlerKey, route.Version);
            services.TryAddScoped(registration.Handler);
        }
    }

    internal static void AddOutgoing(ModuleMessagingRoutes routes, Assembly contractsAssembly)
    {
        foreach (Type contract in contractsAssembly.GetTypes().OrderBy(type => type.FullName, StringComparer.Ordinal))
        {
            foreach (PublishedIntegrationEventAttribute publication in contract.GetCustomAttributes<PublishedIntegrationEventAttribute>())
            {
                if (!contract.IsClass || contract.IsAbstract || contract.ContainsGenericParameters
                    || !contract.IsAssignableTo(typeof(IIntegrationEvent)))
                {
                    throw new InvalidOperationException($"Invalid published integration contract {contract.FullName}.");
                }

                routes.AddOutgoing(contract, publication.Version);
            }
        }
    }

    public static void AddDiscoveredModuleContractConsumers<TDbContext, TUnitOfWork>(
        this IRegistrationConfigurator registration, string instanceId)
        where TDbContext : DbContext where TUnitOfWork : class, ICommandUnitOfWork
    {
        MethodInfo register = typeof(ModuleMessagingRegistration).GetMethod(nameof(ModuleMessagingRegistration.AddModuleContractConsumer))!;
        ModuleMessagingAssemblies scope = ModuleAssemblyDiscovery.ForMessaging(typeof(TDbContext), typeof(TUnitOfWork));
        foreach (IGrouping<Type, InboundRegistration> group in DiscoverInbound(scope.HandlerAssemblies).GroupBy(item => item.Route.Contract))
        {
            Action<IRegistrationConfigurator, string, string> configure = register
                .MakeGenericMethod(typeof(TDbContext), typeof(TUnitOfWork), group.Key)
                .CreateDelegate<Action<IRegistrationConfigurator, string, string>>();
            configure(registration, group.First().Route.Endpoint, instanceId);
        }
    }
}
