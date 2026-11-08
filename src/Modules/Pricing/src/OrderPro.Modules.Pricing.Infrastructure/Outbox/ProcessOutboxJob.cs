using System.Data;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using Quartz;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.Modules.Pricing.Infrastructure.Outbox;

[DisallowConcurrentExecution]
internal sealed class ProcessOutboxJob(
    IDbConnectionFactory dbConnectionFactory,
    IServiceScopeFactory serviceScopeFactory,
    IDateTimeProvider dateTimeProvider,
    IOptions<OutboxOptions> outboxOptions,
    ILogger<ProcessOutboxJob> logger) : IJob
{
    private const string ModuleName = "Pricing";

    public async Task Execute(IJobExecutionContext context)
    {
        logger.LogInformation("Pricing - Beginning to process outbox messages");

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        await using DbTransaction transaction = await connection.BeginTransactionAsync(context.CancellationToken);

        IReadOnlyList<OutboxMessageResponse> outboxMessages = await GetOutboxMessagesAsync(connection, transaction);

        foreach (OutboxMessageResponse outboxMessage in outboxMessages)
        {
            Exception? exception = null;
            try
            {
                IDomainEvent domainEvent = JsonConvert.DeserializeObject<IDomainEvent>(
                    outboxMessage.Content,
                    SerializerSettings.Instance)!;

                if (domainEvent.Id != outboxMessage.Id)
                {
                    throw new InvalidOperationException(
                        $"Deserialized domain event id {domainEvent.Id} does not match outbox message id {outboxMessage.Id}.");
                }

                using IServiceScope scope = serviceScopeFactory.CreateScope();

                IDomainEventHandler[] domainEventHandlers = DomainEventHandlersFactory.GetHandlers(
                   domainEvent.GetType(),
                   scope.ServiceProvider,
                   Application.AssemblyReference.Assembly).ToArray();

                if (domainEventHandlers.Length == 0)
                {
                    logger.LogError(
                        "{Module} - No domain event handler for {EventType}; outbox message {MessageId} left unprocessed",
                        ModuleName,
                        domainEvent.GetType().FullName,
                        outboxMessage.Id);
                    continue;
                }

                foreach (IDomainEventHandler domainEventHandler in domainEventHandlers)
                {
                    await domainEventHandler.Handle(domainEvent, context.CancellationToken);
                }

                // Handlers must leave an OutboxMessageConsumers row; otherwise retry.
                if (!await HasOutboxConsumerAsync(connection, transaction, outboxMessage.Id))
                {
                    logger.LogError(
                        "{Module} - Handlers ran for {MessageId} but no OutboxMessageConsumer was written; left unprocessed",
                        ModuleName,
                        outboxMessage.Id);
                    continue;
                }
            }
            catch (Exception caughtException)
            {
                logger.LogError(
                    caughtException,
                    "{Module} - Exception while processing outbox message {MessageId}",
                    ModuleName,
                    outboxMessage.Id);

                exception = caughtException;
            }

            await UpdateOutboxMessageAsync(connection, transaction, outboxMessage, exception);
        }

        await transaction.CommitAsync(context.CancellationToken);

        logger.LogInformation("Pricing - Completed processing outbox messages");
    }

    private async Task<IReadOnlyList<OutboxMessageResponse>> GetOutboxMessagesAsync(
        IDbConnection connection,
        IDbTransaction transaction)
    {
        string sql =
        $"""
            SELECT TOP (@BatchSize)
                Id AS {nameof(OutboxMessageResponse.Id)},
                Content AS {nameof(OutboxMessageResponse.Content)}
            FROM [pricing].OutboxMessages WITH (UPDLOCK, READPAST, ROWLOCK)
            WHERE ProcessedOnUtc IS NULL
            ORDER BY OccurredOnUtc
        """;

        IEnumerable<OutboxMessageResponse> outboxMessages = await connection.QueryAsync<OutboxMessageResponse>(
            sql,
            new { outboxOptions.Value.BatchSize },
            transaction: transaction);

        return [.. outboxMessages];
    }

    private static async Task<bool> HasOutboxConsumerAsync(
        IDbConnection connection,
        IDbTransaction transaction,
        Guid outboxMessageId)
    {
        const string sql =
        """
            SELECT COUNT(1)
            FROM [pricing].[OutboxMessageConsumers]
            WHERE OutboxMessageId = @OutboxMessageId
        """;

        int count = await connection.ExecuteScalarAsync<int>(
            sql,
            new { OutboxMessageId = outboxMessageId },
            transaction: transaction);

        return count > 0;
    }

    private async Task UpdateOutboxMessageAsync(
        IDbConnection connection,
        IDbTransaction transaction,
        OutboxMessageResponse outboxMessage,
        Exception? exception)
    {
        const string sql =
        """
            UPDATE [pricing].[OutboxMessages]
            SET ProcessedOnUtc = @ProcessedOnUtc,
                Error = @Error
            WHERE Id = @Id
        """;

        await connection.ExecuteAsync(
            sql,
            new { outboxMessage.Id, ProcessedOnUtc = dateTimeProvider.UtcNow, Error = exception?.ToString() },
            transaction: transaction);
    }

    internal sealed record OutboxMessageResponse(Guid Id, string Content);
}
