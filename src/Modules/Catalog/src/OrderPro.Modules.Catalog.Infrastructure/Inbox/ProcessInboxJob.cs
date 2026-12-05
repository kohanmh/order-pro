using System.Data;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using Quartz;

namespace OrderPro.Modules.Catalog.Infrastructure.Inbox;

[DisallowConcurrentExecution]
internal sealed class ProcessInboxJob(
    IDbConnectionFactory dbConnectionFactory,
    IServiceScopeFactory serviceScopeFactory,
    IDateTimeProvider dateTimeProvider,
    IOptions<InboxOptions> inboxOptions,
    ILogger<ProcessInboxJob> logger) : IJob
{
    private const string ModuleName = "Catalog";

    public async Task Execute(IJobExecutionContext context)
    {
        logger.LogInformation("Catalog - Beginning to process inbox messages");

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(context.CancellationToken);
        await using DbTransaction transaction = await connection.BeginTransactionAsync(context.CancellationToken);

        IReadOnlyList<InboxMessageResponse> inboxMessages = await GetInboxMessagesAsync(connection, transaction, context.CancellationToken);

        foreach (InboxMessageResponse inboxMessage in inboxMessages)
        {
            Exception? exception = null;

            try
            {
                IIntegrationEvent integrationEvent = JsonConvert.DeserializeObject<IIntegrationEvent>(
                    inboxMessage.Content,
                    SerializerSettings.Instance)!;

                using IServiceScope scope = serviceScopeFactory.CreateScope();

                IIntegrationEventHandler[] handlers = IntegrationEventHandlersFactory.GetHandlers(
                    integrationEvent.GetType(),
                    scope.ServiceProvider,
                    Presentation.AssemblyReference.Assembly).ToArray();

                if (handlers.Length == 0)
                {
                    // Leave ProcessedOnUtc null so the message is retried after handlers are deployed.
                    logger.LogError(
                        "{Module} - No integration event handler for {EventType}; inbox message {MessageId} left unprocessed",
                        ModuleName,
                        integrationEvent.GetType().FullName,
                        inboxMessage.Id);
                    continue;
                }

                foreach (IIntegrationEventHandler integrationEventHandler in handlers)
                {
                    await integrationEventHandler.Handle(integrationEvent, context.CancellationToken);
                }
            }
            catch (Exception caughtException)
            {
                logger.LogError(
                    caughtException,
                    "{Module} - Exception while processing inbox message {MessageId}",
                    ModuleName,
                    inboxMessage.Id);

                exception = caughtException;
            }

            await UpdateInboxMessageAsync(connection, transaction, inboxMessage, exception, context.CancellationToken);
        }

        await transaction.CommitAsync(context.CancellationToken);

        logger.LogInformation("Catalog - Completed processing inbox messages");
    }

    private async Task<IReadOnlyList<InboxMessageResponse>> GetInboxMessagesAsync(
        IDbConnection connection,
        IDbTransaction transaction,
        CancellationToken cancellationToken)
    {
        const string sql =
        $"""
            SELECT TOP (@BatchSize)
                Id AS {nameof(InboxMessageResponse.Id)},
                Content AS {nameof(InboxMessageResponse.Content)}
            FROM [catalog].[InboxMessages] WITH (UPDLOCK, READPAST, ROWLOCK)
            WHERE ProcessedOnUtc IS NULL
            ORDER BY OccurredOnUtc
         """;

        IEnumerable<InboxMessageResponse> inboxMessages =
            await connection.QueryAsync<InboxMessageResponse>(new CommandDefinition(
                sql,
                new { inboxOptions.Value.BatchSize },
                transaction: transaction, cancellationToken: cancellationToken));

        return inboxMessages.AsList();
    }

    private async Task UpdateInboxMessageAsync(
        IDbConnection connection,
        IDbTransaction transaction,
        InboxMessageResponse inboxMessage,
        Exception? exception,
        CancellationToken cancellationToken)
    {
        const string sql =
        """
            UPDATE [catalog].[InboxMessages] SET ProcessedOnUtc = @ProcessedOnUtc, Error = @Error WHERE Id = @Id
        """;

        await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {inboxMessage.Id,ProcessedOnUtc = dateTimeProvider.UtcNow,Error = exception?.ToString()},
            transaction: transaction, cancellationToken: cancellationToken));
    }

    internal sealed record InboxMessageResponse(Guid Id, string Content);
}
