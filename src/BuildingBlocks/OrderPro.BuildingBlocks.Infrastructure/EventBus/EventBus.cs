using System.Reflection;
using MassTransit;
using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.BuildingBlocks.Infrastructure.EventBus;

internal sealed class EventBus(IBus bus) : IEventBus
{
    public Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
        where T : IIntegrationEvent
    {
        Guid correlationId = ReadGuid(integrationEvent, "CorrelationId")
            ?? ReadGuid(integrationEvent, "OrderId")
            ?? Guid.Empty;

        return bus.Publish(
            integrationEvent,
            integrationEvent.GetType(),
            Pipe.Execute<PublishContext>(context =>
            {
                if (correlationId != Guid.Empty)
                {
                    context.CorrelationId = correlationId;
                }
            }),
            cancellationToken);
    }

    internal static Guid? ReadGuid(object message, string propertyName)
    {
        PropertyInfo? property = message.GetType().GetProperty(propertyName);
        return property?.GetValue(message) is Guid value && value != Guid.Empty ? value : null;
    }
}
