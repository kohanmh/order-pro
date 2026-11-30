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

namespace OrderPro.Modules.Ordering.Infrastructure.Outbox;

[DisallowConcurrentExecution]
internal sealed class ProcessOutboxJob(
    IDbConnectionFactory dbConnectionFactory,
    IServiceScopeFactory serviceScopeFactory,
    IDateTimeProvider dateTimeProvider,
    IOptions<OutboxOptions> outboxOptions,
    ILogger<ProcessOutboxJob> logger) : IJob
{
    private const string ModuleName = "Ordering";

    public async Task Execute(IJobExecutionContext context)
    {
        logger.LogInformation("Ordering - Beginning to process outbox messages");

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

                using IServiceScope scope = serviceScopeFactory.CreateScope();

                IEnumerable<IDomainEventHandler> domainEventHandlers = DomainEventHandlersFactory.GetHandlers(
                   domainEvent.GetType(),
                   scope.ServiceProvider,
                   Application.AssemblyReference.Assembly);

                foreach (IDomainEventHandler domainEventHandler in domainEventHandlers)
                {
                    await domainEventHandler.Handle(domainEvent, context.CancellationToken);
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

        logger.LogInformation("Ordering - Completed processing outbox messages");
    }

    private async Task<IReadOnlyList<OutboxMessageResponse>> GetOutboxMessagesAsync(
        IDbConnection connection,
        IDbTransaction transaction)
    {
        string sql =
        $"""
            SELECT TOP (@BatchSize)
                Id AS {nameof(OutboxMessageResponse.Id)},
                Content AS {nameof(OutboxMessageResponse.Content)},
                AttemptCount AS {nameof(OutboxMessageResponse.AttemptCount)}
            FROM [ordering].OutboxMessages WITH (UPDLOCK, READPAST, ROWLOCK)
            WHERE ProcessedOnUtc IS NULL
                AND DeadLetteredAtUtc IS NULL
                AND (NextAttemptAtUtc IS NULL OR NextAttemptAtUtc <= @NowUtc)
            ORDER BY OccurredOnUtc
        """;

        IEnumerable<OutboxMessageResponse> outboxMessages = await connection.QueryAsync<OutboxMessageResponse>(
            sql,
            new { outboxOptions.Value.BatchSize, NowUtc = dateTimeProvider.UtcNow },
            transaction: transaction);

        return [.. outboxMessages];
    }

    private async Task UpdateOutboxMessageAsync(
        IDbConnection connection,
        IDbTransaction transaction,
        OutboxMessageResponse outboxMessage,
        Exception? exception)
    {
        DateTime now = dateTimeProvider.UtcNow;
        int attempt = outboxMessage.AttemptCount + 1;
        (DateTime? processed, DateTime? nextAttempt, DateTime? deadLettered) =
            OutboxRetryPolicy.Decide(exception, attempt, outboxOptions.Value.MaxAttempts, now);

        const string sql =
        """
            UPDATE [ordering].[OutboxMessages]
            SET ProcessedOnUtc = @ProcessedOnUtc,
                Error = @Error,
                AttemptCount = @AttemptCount,
                LastAttemptAtUtc = @LastAttemptAtUtc,
                NextAttemptAtUtc = @NextAttemptAtUtc,
                DeadLetteredAtUtc = @DeadLetteredAtUtc
            WHERE Id = @Id
        """;

        await connection.ExecuteAsync(
            sql,
            new
            {
                outboxMessage.Id,
                ProcessedOnUtc = processed,
                Error = exception?.ToString(),
                AttemptCount = attempt,
                LastAttemptAtUtc = now,
                NextAttemptAtUtc = nextAttempt,
                DeadLetteredAtUtc = deadLettered
            },
            transaction: transaction);
    }

    internal sealed record OutboxMessageResponse(Guid Id, string Content, int AttemptCount);
}
