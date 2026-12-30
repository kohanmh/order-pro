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
    IDbConnectionFactory dbConnectionFactory,
    IServiceScopeFactory serviceScopeFactory,
    IDateTimeProvider dateTimeProvider,
    ILogger<ProcessDistributorTransferEventsJob> logger) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(context.CancellationToken);
        await using DbTransaction transaction = await connection.BeginTransactionAsync(context.CancellationToken);
        DateTime now = dateTimeProvider.UtcNow;

        IReadOnlyList<TransferEventRow> rows = (await connection.QueryAsync<TransferEventRow>(
            new CommandDefinition(
                """
                SELECT TOP (100)
                    EventId, BatchId, VendorOrderId, OrderId, EventType, Payload, OccurredAtUtc, AttemptCount
                FROM inventory.DistributorTransferEvents WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE ProcessedAtUtc IS NULL
                  AND (NextAttemptAtUtc IS NULL OR NextAttemptAtUtc <= @Now)
                ORDER BY OccurredAtUtc, EventId
                """,
                new { Now = now },
                transaction,
                cancellationToken: context.CancellationToken))).AsList();

        using IServiceScope scope = serviceScopeFactory.CreateScope();
        IEventBus bus = scope.ServiceProvider.GetRequiredService<IEventBus>();

        foreach (TransferEventRow row in rows)
        {
            try
            {
                await PublishAsync(bus, row, context.CancellationToken);
                await connection.ExecuteAsync(
                    new CommandDefinition(
                        """
                        UPDATE inventory.DistributorTransferEvents
                        SET ProcessedAtUtc = @Now, AttemptCount = AttemptCount + 1, LastError = NULL
                        WHERE EventId = @EventId AND ProcessedAtUtc IS NULL
                        """,
                        new { Now = now, row.EventId },
                        transaction,
                        cancellationToken: context.CancellationToken));
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Distributor transfer event {EventId} failed", row.EventId);
                await connection.ExecuteAsync(
                    new CommandDefinition(
                        """
                        UPDATE inventory.DistributorTransferEvents
                        SET AttemptCount = AttemptCount + 1,
                            NextAttemptAtUtc = DATEADD(second, 30, @Now),
                            LastError = LEFT(@Error, 1000)
                        WHERE EventId = @EventId AND ProcessedAtUtc IS NULL
                        """,
                        new { Now = now, row.EventId, Error = exception.Message },
                        transaction,
                        cancellationToken: context.CancellationToken));
            }
        }

        await transaction.CommitAsync(context.CancellationToken);
    }

    private static Task PublishAsync(IEventBus bus, TransferEventRow row, CancellationToken cancellationToken)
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
    private sealed class TransferEventRow
    {
        public Guid EventId { get; set; }
        public Guid BatchId { get; set; }
        public Guid VendorOrderId { get; set; }
        public Guid OrderId { get; set; }
        public string EventType { get; set; } = string.Empty;
        public string Payload { get; set; } = "{}";
        public DateTime OccurredAtUtc { get; set; }
        public int AttemptCount { get; set; }
    }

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
