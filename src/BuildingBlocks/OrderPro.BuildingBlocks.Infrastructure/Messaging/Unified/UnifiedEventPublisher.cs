using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

internal sealed class UnifiedEventPublisher<TModule, TDbContext>(
    TDbContext context, ModuleMessagingRoutes routes, ModuleMessagingOptions settings)
    : ITransactionalEventPublisher<TModule> where TDbContext : DbContext
{
    public Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
        where T : IIntegrationEvent => PublishAsync(integrationEvent, new EventDeliveryOptions(), cancellationToken);

    public Task PublishAsync<T>(T integrationEvent, EventDeliveryOptions options, CancellationToken cancellationToken = default)
        where T : IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();

        long started = Stopwatch.GetTimestamp();
        Type type = integrationEvent.GetType();
        string contract = MessageUrn.ForTypeString(type);
        if (integrationEvent.Id == Guid.Empty
            || !routes.Outbound.TryGetValue((contract, options.ContractVersion), out Type? registered) || registered != type
            || !Enum.IsDefined(options.ConfirmationMode))
        {
            throw new InvalidOperationException("Unregistered transactional event, version or message identifier.");
        }

        string[] targets = [.. options.TargetModules.Select(ModuleMessagingRoutes.ValidateModule).Distinct(StringComparer.Ordinal)];
        if (options.ConfirmationMode == ConfirmationMode.InboxPersisted && targets.Length == 0)
        {
            throw new InvalidOperationException("Inbox confirmation requires at least one explicitly routed destination.");
        }

        string body = JsonSerializer.Serialize(integrationEvent, type, ModuleOutboxContracts.Serializer);
        string? headers = options.Headers is null ? null : JsonSerializer.Serialize(options.Headers, ModuleOutboxContracts.Serializer);
        if (Encoding.UTF8.GetByteCount(body) > settings.MaximumPayloadBytes
            || (headers is not null && Encoding.UTF8.GetByteCount(headers) > 16_384))
        {
            throw new InvalidOperationException("The transactional message exceeds configured limits.");
        }

        if (targets.Length == 0)
        {
            context.Set<OutboxMessage>().Add(Create(integrationEvent, contract, body, headers, options, null));
        }
        else
        {
            foreach (string target in targets)
            {
                context.Set<OutboxMessage>().Add(Create(integrationEvent, contract, body, headers, options, target));
            }
        }

        UnifiedMessagingDiagnostics.RecordStage(routes.Module, "outbox.stage", started);
        return Task.CompletedTask;
    }

    private OutboxMessage Create(IIntegrationEvent integrationEvent, string contract, string body, string? headers,
        EventDeliveryOptions options, string? target) =>
        new()
        {
            Id = DeliveryId(integrationEvent.Id, target, options.SeparateBroadcastDeliveryId),
            EventId = integrationEvent.Id,
            EventKind = EventKind.Integration,
            Type = contract,
            ContractVersion = options.ContractVersion,
            Content = body,
            Headers = headers,
            SourceModule = routes.Module,
            TargetModule = target,
            Destination = target is null ? null : $"queue:{ModuleMessagingRoutes.Queue(target)}",
            CorrelationId = options.CorrelationId
                ?? OrderPro.BuildingBlocks.Infrastructure.EventBus.IntegrationEventCorrelation.ReadGuid(integrationEvent, "CorrelationId")
                ?? OrderPro.BuildingBlocks.Infrastructure.EventBus.IntegrationEventCorrelation.ReadGuid(integrationEvent, "OrderId"),
            CausationId = options.CausationId,
            ConfirmationMode = options.ConfirmationMode,
            ConfirmationTimeout = settings.ConfirmationTimeoutSeconds,
            Status = OutboxStatus.Pending
        };

    private Guid DeliveryId(Guid id, string? target, bool separateBroadcastDeliveryId)
    {
        if (target is not null)
        {
            return StableDeliveryId(id, routes.Module, target, "event");
        }
        return separateBroadcastDeliveryId ? StableDeliveryId(id, routes.Module, "broadcast", "event") : id;
    }

    internal static Guid StableDeliveryId(Guid id, string source, string target, string kind)
    {
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes($"{kind}:{id:D}:{source}:{target}"));
        return new Guid(digest.AsSpan(0, 16));
    }
}
