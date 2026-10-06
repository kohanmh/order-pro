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
        string cacheKey = $"{assembly.GetName().Name}{type.FullName}";
        Type[] domainEventHandlerTypes = HandlersDictionary.GetOrAdd(
            cacheKey,
            _ =>
            [
                .. assembly.GetTypes()
                    .Where(t => t.IsAssignableTo(typeof(IDomainEventHandler<>).MakeGenericType(type)))
            ]);

        if (domainEventHandlerTypes.Length == 0)
        {
            throw new InvalidOperationException(
                $"No domain event handlers were registered for '{type.FullName}'.");
        }

        List<IDomainEventHandler> handlers = [];
        foreach (Type domainEventHandlerType in domainEventHandlerTypes)
        {
            object domainEventHandler = serviceProvider.GetRequiredService(domainEventHandlerType);

            handlers.Add((domainEventHandler as IDomainEventHandler)!);
        }

        return handlers;
    }
}
