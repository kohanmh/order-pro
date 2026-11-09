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
        string key = $"{assembly.GetName().Name}:{type.FullName}";

        Type[] domainEventHandlerTypes = HandlersDictionary.GetOrAdd(key, _ => Discover(type, assembly));

        // Do not keep an empty miss in the cache (e.g. first probe before handlers are loadable).
        if (domainEventHandlerTypes.Length == 0)
        {
            HandlersDictionary.TryRemove(key, out _);
        }

        return domainEventHandlerTypes
            .Select(handlerType => (IDomainEventHandler)serviceProvider.GetRequiredService(handlerType));
    }

    private static Type[] Discover(Type domainEventType, Assembly assembly) =>
        assembly.GetTypes()
            .Where(static t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.IsAssignableTo(typeof(IDomainEventHandler<>).MakeGenericType(domainEventType)))
            .ToArray();
}
