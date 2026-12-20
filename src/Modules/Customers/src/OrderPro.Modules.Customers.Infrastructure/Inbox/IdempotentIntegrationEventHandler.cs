using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;

namespace OrderPro.Modules.Customers.Infrastructure.Inbox;

internal sealed class IdempotentIntegrationEventHandler<TIntegrationEvent>(
    IIntegrationEventHandler<TIntegrationEvent> decorated,
    [FromKeyedServices(typeof(CustomersWriteModule))] IDbConnectionFactory dbConnectionFactory)
    : IntegrationEventHandler<TIntegrationEvent>
    where TIntegrationEvent : IIntegrationEvent
{
    public override async Task Handle(
        TIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        var inboxMessageConsumer = new InboxMessageConsumer(integrationEvent.Id, decorated.GetType().Name);

        if (await InboxConsumerExistsAsync(connection, inboxMessageConsumer, cancellationToken))
        {
            return;
        }

        await decorated.Handle(integrationEvent, cancellationToken);

        await InsertInboxConsumerAsync(connection, inboxMessageConsumer, cancellationToken);
    }

    private static async Task<bool> InboxConsumerExistsAsync(
        DbConnection dbConnection,
        InboxMessageConsumer inboxMessageConsumer,
        CancellationToken cancellationToken)
    {
        const string sql =
        """
            SELECT CASE WHEN EXISTS (
                SELECT 1
                FROM [customers].[InboxMessageConsumers]
                WHERE InboxMessageId = @InboxMessageId
                AND Name = @Name
            )
            THEN CAST(1 AS bit)
            ELSE CAST(0 AS bit)
            END
        """;

        return await dbConnection.ExecuteScalarAsync<bool>(new CommandDefinition(sql, inboxMessageConsumer, cancellationToken: cancellationToken));
    }

    private static async Task InsertInboxConsumerAsync(DbConnection dbConnection, InboxMessageConsumer inboxMessageConsumer, CancellationToken cancellationToken)
    {
        const string sql =
        """
            INSERT INTO [customers].InboxMessageConsumers(InboxMessageId, Name)
            VALUES (@InboxMessageId, @Name)
        """;

        await dbConnection.ExecuteAsync(new CommandDefinition(sql, inboxMessageConsumer, cancellationToken: cancellationToken));
    }
}
