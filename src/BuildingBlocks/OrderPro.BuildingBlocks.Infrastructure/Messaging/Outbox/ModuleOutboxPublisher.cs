using System.Text.Json;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;

/// <summary>Stages a module message in the current scoped context for its normal UnitOfWork to save.</summary>
public sealed class ModuleOutboxPublisher<TModule, TDbContext> : ITransactionalEventPublisher<TModule>
    where TDbContext : DbContext
{
    private readonly TDbContext context;
    private readonly IReadOnlyDictionary<string, Type> contracts;

    internal ModuleOutboxPublisher(TDbContext context, ModuleOutboxContracts contracts)
    {
        this.context = context;
        this.contracts = contracts.Types;
    }

    public Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
        where T : IIntegrationEvent => PublishAsync(integrationEvent, new ModuleOutboxMetadata(), cancellationToken);

    Task ITransactionalEventPublisher<TModule>.PublishAsync<T>(
        T integrationEvent, EventDeliveryOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.ConfirmationMode != ConfirmationMode.None || options.TargetModules.Count != 0 || options.ContractVersion != 1
            || options.CausationId is not null)
        {
            throw new InvalidOperationException("The selected delivery options require unified module messaging.");
        }

        return PublishAsync(integrationEvent,
            new ModuleOutboxMetadata(options.CorrelationId, Headers: options.Headers), cancellationToken);
    }

    public Task PublishAsync<T>(T integrationEvent, ModuleOutboxMetadata metadata, CancellationToken cancellationToken = default)
        where T : IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(metadata);
        cancellationToken.ThrowIfCancellationRequested();

        Type type = integrationEvent.GetType();
        string contract = MessageUrn.ForTypeString(type);
        if (!contracts.TryGetValue(contract, out Type? registered) || registered != type || integrationEvent.Id == Guid.Empty)
        {
            throw new InvalidOperationException("The message has no stable id or is not registered for this module outbox.");
        }

        if (metadata is { Destination.IsAbsoluteUri: false } || metadata.Destination?.AbsoluteUri.Length > 1_024
            || metadata.RoutingKey?.Length > 255)
        {
            throw new ArgumentException("Invalid module outbox destination or routing key.", nameof(metadata));
        }

        JsonSerializerOptions serializer = ModuleOutboxContracts.Serializer;
        context.Set<ModuleOutboxMessage>().Add(new ModuleOutboxMessage
        {
            Id = integrationEvent.Id,
            Contract = contract,
            Body = JsonSerializer.Serialize(integrationEvent, type, serializer),
            Headers = metadata.Headers is null ? null : JsonSerializer.Serialize(metadata.Headers, serializer),
            CorrelationId = metadata.CorrelationId
                ?? OrderPro.BuildingBlocks.Infrastructure.EventBus.IntegrationEventCorrelation.ReadGuid(integrationEvent, "CorrelationId")
                ?? OrderPro.BuildingBlocks.Infrastructure.EventBus.IntegrationEventCorrelation.ReadGuid(integrationEvent, "OrderId"),
            ConversationId = metadata.ConversationId,
            RequestId = metadata.RequestId,
            Destination = metadata.Destination?.AbsoluteUri,
            RoutingKey = metadata.RoutingKey
        });

        return Task.CompletedTask;
    }
}
