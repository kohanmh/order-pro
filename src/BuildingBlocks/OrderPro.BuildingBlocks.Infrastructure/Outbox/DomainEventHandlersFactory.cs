using System.Collections.Concurrent;
using System.Reflection;
using OrderPro.BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace OrderPro.BuildingBlocks.Infrastructure.Outbox;

public static class DomainEventHandlersFactory
{
    private static readonly ConcurrentDictionary<string, Type[]> HandlersDictionary = new();

    public static IEnumerable<IDomainEventHandler> GetHandlers(
        Type type,
        IServiceProvider serviceProvider,
        Assembly assembly)
    {
        // Prefer AssemblyQualifiedName so simple-name collisions cannot poison the cache.
        // Never keep an empty discovery result — a first miss must be retried.
        string key = $"{assembly.FullName}:{type.AssemblyQualifiedName}";

        Type[] domainEventHandlerTypes = HandlersDictionary.GetOrAdd(key, _ => Discover(type, assembly));

        if (domainEventHandlerTypes.Length == 0)
        {
            HandlersDictionary.TryRemove(key, out _);
            domainEventHandlerTypes = Discover(type, assembly);
            if (domainEventHandlerTypes.Length > 0)
            {
                HandlersDictionary[key] = domainEventHandlerTypes;
            }
        }

        List<IDomainEventHandler> handlers = [];
        foreach (Type domainEventHandlerType in domainEventHandlerTypes)
        {
            object domainEventHandler = serviceProvider.GetRequiredService(domainEventHandlerType);

            handlers.Add((domainEventHandler as IDomainEventHandler)!);
        }

        return handlers;
    }

    private static Type[] Discover(Type domainEventType, Assembly assembly) =>
        assembly.GetTypes()
            .Where(static t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.IsAssignableTo(typeof(IDomainEventHandler<>).MakeGenericType(domainEventType)))
            .ToArray();
}
