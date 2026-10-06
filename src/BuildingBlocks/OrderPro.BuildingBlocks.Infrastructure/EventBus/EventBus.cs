using MassTransit;
using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.BuildingBlocks.Infrastructure.EventBus;

internal sealed class EventBus(IBus bus) : IEventBus
{
    public Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
        where T : IIntegrationEvent
        => bus.Publish(integrationEvent, integrationEvent.GetType(), cancellationToken);
}
