using System.Collections.Concurrent;
using System.Reflection;
using OrderPro.BuildingBlocks.Application.EventBus;
using Microsoft.Extensions.DependencyInjection;

namespace OrderPro.BuildingBlocks.Infrastructure.Inbox;

public static class IntegrationEventHandlersFactory
{
    private static readonly ConcurrentDictionary<string, Type[]> HandlersDictionary = new();

    public static IEnumerable<IIntegrationEventHandler> GetHandlers(
        Type type,
        IServiceProvider serviceProvider,
        Assembly assembly)
    {
        // Prefer AssemblyQualifiedName so different loads of the same simple name do not collide.
        // Never cache an empty result — a first miss (e.g. before handlers were deployed) must retry.
        string key = $"{assembly.FullName}:{type.AssemblyQualifiedName}";

        Type[] integrationEventHandlerTypes = HandlersDictionary.GetOrAdd(key, _ => Discover(type, assembly));

        if (integrationEventHandlerTypes.Length == 0)
        {
            HandlersDictionary.TryRemove(key, out _);
            integrationEventHandlerTypes = Discover(type, assembly);
            if (integrationEventHandlerTypes.Length > 0)
            {
                HandlersDictionary[key] = integrationEventHandlerTypes;
            }
        }

        List<IIntegrationEventHandler> handlers = [];
        foreach (Type integrationEventHandlerType in integrationEventHandlerTypes)
        {
            object integrationEventHandler = serviceProvider.GetRequiredService(integrationEventHandlerType);

            handlers.Add((integrationEventHandler as IIntegrationEventHandler)!);
        }

        return handlers;
    }

    private static Type[] Discover(Type integrationEventType, Assembly assembly) =>
        assembly.GetTypes()
            .Where(static t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.IsAssignableTo(typeof(IIntegrationEventHandler<>).MakeGenericType(integrationEventType)))
            .ToArray();
}
