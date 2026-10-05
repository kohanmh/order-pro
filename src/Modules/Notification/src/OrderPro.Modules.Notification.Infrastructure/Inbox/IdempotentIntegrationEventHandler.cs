using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;

namespace OrderPro.Modules.Notification.Infrastructure.Inbox;

internal sealed class IdempotentIntegrationEventHandler<TIntegrationEvent>(
    IIntegrationEventHandler<TIntegrationEvent> decorated,
    IDbConnectionFactory dbConnectionFactory)
    : IntegrationEventHandler<TIntegrationEvent>
    where TIntegrationEvent : IIntegrationEvent
{
    public override async Task Handle(
        TIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        var inboxMessageConsumer = new InboxMessageConsumer(integrationEvent.Id, decorated.GetType().Name);

        if (await InboxConsumerExistsAsync(connection, inboxMessageConsumer))
        {
            return;
        }

        await decorated.Handle(integrationEvent, cancellationToken);

        await InsertInboxConsumerAsync(connection, inboxMessageConsumer);
    }

    private static async Task<bool> InboxConsumerExistsAsync(
        DbConnection dbConnection,
        InboxMessageConsumer inboxMessageConsumer)
    {
        const string sql =
        """
            SELECT CASE WHEN EXISTS (
                SELECT 1
                FROM [notification].[InboxMessageConsumers]
                WHERE InboxMessageId = @InboxMessageId
                AND Name = @Name
            )
            THEN CAST(1 AS bit)
            ELSE CAST(0 AS bit)
            END
        """;

        return await dbConnection.ExecuteScalarAsync<bool>(sql, inboxMessageConsumer);
    }

    private static async Task InsertInboxConsumerAsync(DbConnection dbConnection, InboxMessageConsumer inboxMessageConsumer)
    {
        const string sql =
        """
            INSERT INTO [notification].InboxMessageConsumers(InboxMessageId, Name)
            VALUES (@InboxMessageId, @Name)
        """;

        await dbConnection.ExecuteAsync(sql, inboxMessageConsumer);
    }
}
