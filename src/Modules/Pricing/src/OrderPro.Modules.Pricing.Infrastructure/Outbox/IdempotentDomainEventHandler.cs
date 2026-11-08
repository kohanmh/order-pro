using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.Modules.Pricing.Infrastructure.Outbox;

internal sealed class IdempotentDomainEventHandler<TDomainEvent>(
    IDomainEventHandler<TDomainEvent> decorated,
    IDbConnectionFactory dbConnectionFactory)
    : DomainEventHandler<TDomainEvent>
    where TDomainEvent : IDomainEvent
{
    public override async Task Handle(TDomainEvent domainEvent, CancellationToken cancellationToken = default)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        Guid outboxMessageId = domainEvent.Id;
        // Use the concrete handler type name (Scrutor decorator must expose the inner type).
        string consumerName = decorated.GetType().Name;

        if (await OutboxConsumerExistsAsync(connection, outboxMessageId, consumerName))
        {
            return;
        }

        await decorated.Handle(domainEvent, cancellationToken);

        await InsertOutboxConsumerAsync(connection, outboxMessageId, consumerName);
    }

    private static async Task<bool> OutboxConsumerExistsAsync(
        DbConnection dbConnection,
        Guid outboxMessageId,
        string name)
    {
        // COUNT + int avoids Dapper/SQL bit quirks with ExecuteScalarAsync<bool>.
        const string sql =
        """
            SELECT COUNT(1)
            FROM [pricing].[OutboxMessageConsumers]
            WHERE OutboxMessageId = @OutboxMessageId
              AND Name = @Name
        """;

        int count = await dbConnection.ExecuteScalarAsync<int>(
            sql,
            new { OutboxMessageId = outboxMessageId, Name = name });

        return count > 0;
    }

    private static async Task InsertOutboxConsumerAsync(
        DbConnection dbConnection,
        Guid outboxMessageId,
        string name)
    {
        const string sql =
        """
            IF NOT EXISTS (
                SELECT 1
                FROM [pricing].[OutboxMessageConsumers]
                WHERE OutboxMessageId = @OutboxMessageId
                  AND Name = @Name)
            INSERT INTO [pricing].[OutboxMessageConsumers](OutboxMessageId, Name)
            VALUES (@OutboxMessageId, @Name)
        """;

        await dbConnection.ExecuteAsync(
            sql,
            new { OutboxMessageId = outboxMessageId, Name = name });
    }
}
