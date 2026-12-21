namespace OrderPro.BuildingBlocks.Application.EventBus;

/// <summary>Stages an integration event in the owning module's unit of work.</summary>
#pragma warning disable S2326 // The module marker selects a distinct scoped service.
public interface ITransactionalEventPublisher<TModule>
#pragma warning restore S2326
{
    Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
        where T : IIntegrationEvent;

    Task PublishAsync<T>(T integrationEvent, EventDeliveryOptions options, CancellationToken cancellationToken = default)
        where T : IIntegrationEvent;
}
