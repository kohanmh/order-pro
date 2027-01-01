using OrderPro.Modules.Inventory.Domain.Distributor;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Infrastructure.Database;
using System.Data.Common;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.Modules.Inventory.IntegrationEvents;
using Quartz;

namespace OrderPro.Modules.Inventory.Infrastructure.Distributor;

[DisallowConcurrentExecution]
internal sealed class ProcessDistributorTransferEventsJob(

    IServiceScopeFactory serviceScopeFactory,
    IDateTimeProvider dateTimeProvider,
    ILogger<ProcessDistributorTransferEventsJob> logger) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        CancellationToken ct = context.CancellationToken;
        for (int i = 0; i < 100; i++)
        {
            Guid? eventId = null;
            int attempts = 0;
            DateTime now = dateTimeProvider.UtcNow;
            try
            {
                await using AsyncServiceScope scope = serviceScopeFactory.CreateAsyncScope();
                IUnitOfWork uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                ITransactionExecutor<IUnitOfWork> executor = scope.ServiceProvider.GetRequiredService<ITransactionExecutor<IUnitOfWork>>();
                IDistributorTransferEventCommandRepository events = scope.ServiceProvider.GetRequiredService<IDistributorTransferEventCommandRepository>();
                ITransactionalEventPublisher<InventoryWriteModule> bus = scope.ServiceProvider.GetRequiredService<ITransactionalEventPublisher<InventoryWriteModule>>();
                await executor.ExecuteAsync(uow, async token =>
                {
                    DistributorTransferEvent? row = await events.ClaimNextAsync(now, token);
                    if (row is null)
                    {
                        return Result.Success();
                    }
                    eventId = row.Id;
                    attempts = row.AttemptCount;
                    await PublishAsync(bus, row, token);
                    row.MarkProcessed(now);
                    return Result.Success();
                }, TransactionIsolation.ReadCommitted, ct);
                if (eventId is null)
                {
                    break;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException && eventId is Guid)
            {
                logger.LogError(exception, "Distributor transfer event {EventId} failed", eventId);
                await using AsyncServiceScope retryScope = serviceScopeFactory.CreateAsyncScope();
                IUnitOfWork uow = retryScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                ITransactionExecutor<IUnitOfWork> executor = retryScope.ServiceProvider.GetRequiredService<ITransactionExecutor<IUnitOfWork>>();
                IDistributorTransferEventCommandRepository events = retryScope.ServiceProvider.GetRequiredService<IDistributorTransferEventCommandRepository>();
                await executor.ExecuteAsync(uow, async token =>
                {
                    DistributorTransferEvent? row = await events.ClaimByIdAsync(eventId.Value, token);
                    if (row is not null && row.ProcessedAtUtc is null && row.AttemptCount == attempts)
                    {
                        row.RecordFailure(now, exception.Message);
                    }
                    return Result.Success();
                }, TransactionIsolation.ReadCommitted, ct);
            }
        }
    }
    private static Task PublishAsync(ITransactionalEventPublisher<InventoryWriteModule> bus, DistributorTransferEvent row, CancellationToken cancellationToken)
    {
        EventPayload payload = JsonSerializer.Deserialize<EventPayload>(row.Payload) ?? new EventPayload();
        return row.EventType switch
        {
            "DistributorOrderAccepted" => bus.PublishAsync(
                new DistributorOrderAcceptedIntegrationEvent(
                    row.EventId, row.OccurredAtUtc, row.EventId, row.BatchId, row.OrderId, row.VendorOrderId,
                    payload.VendorBranchId, payload.ExternalOrderId, payload.ExternalInvoiceId,
                    payload.ExternalInvoiceNumber, payload.ExternalStatusCode),
                cancellationToken),
            "DistributorOrderRejected" => bus.PublishAsync(
                new DistributorOrderRejectedIntegrationEvent(
                    row.EventId, row.OccurredAtUtc, row.EventId, row.BatchId, row.OrderId, row.VendorOrderId,
                    payload.VendorBranchId, payload.ExternalOrderId, payload.ExternalInvoiceId,
                    payload.ExternalInvoiceNumber, payload.ExternalStatusCode),
                cancellationToken),
            "DistributorOrderReconciled" => bus.PublishAsync(
                new DistributorOrderReconciledIntegrationEvent(
                    row.EventId, row.OccurredAtUtc, row.EventId, row.BatchId, row.OrderId, row.VendorOrderId,
                    payload.VendorBranchId, payload.ExternalOrderId, payload.ExternalInvoiceId,
                    payload.ExternalInvoiceNumber, payload.ExternalStatusCode),
                cancellationToken),
            "DistributorOrderOutcomeUnknown" => bus.PublishAsync(
                new DistributorOrderOutcomeUnknownIntegrationEvent(
                    row.EventId, row.OccurredAtUtc, row.EventId, row.BatchId, row.OrderId, row.VendorOrderId,
                    payload.VendorBranchId, payload.ExternalOrderId, payload.ExternalInvoiceId,
                    payload.ExternalInvoiceNumber, payload.ExternalStatusCode),
                cancellationToken),
            _ => Task.CompletedTask
        };
    }

#pragma warning disable S3459
private sealed class EventPayload
    {
        public Guid VendorBranchId { get; set; }
        public string? ExternalOrderId { get; set; }
        public string? ExternalInvoiceId { get; set; }
        public string? ExternalInvoiceNumber { get; set; }
        public string? ExternalStatusCode { get; set; }
    }
#pragma warning restore S3459
}
