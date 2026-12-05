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
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        var outboxMessageConsumer = new OutboxMessageConsumer(domainEvent.Id, decorated.GetType().Name);

        if (await OutboxConsumerExistsAsync(connection, outboxMessageConsumer, cancellationToken))
        {
            return;
        }

        await decorated.Handle(domainEvent, cancellationToken);

        await InsertOutboxConsumerAsync(connection, outboxMessageConsumer, cancellationToken);
    }

    private static async Task<bool> OutboxConsumerExistsAsync(DbConnection dbConnection, OutboxMessageConsumer outboxMessageConsumer, CancellationToken cancellationToken)
    {
        const string sql =
        """
            SELECT COUNT(1)
            FROM [pricing].[OutboxMessageConsumers]
            WHERE OutboxMessageId = @OutboxMessageId
              AND Name = @Name
        """;

        int count = await dbConnection.ExecuteScalarAsync<int>(new CommandDefinition(sql, outboxMessageConsumer, cancellationToken: cancellationToken));

        return count > 0;
    }

    private static async Task InsertOutboxConsumerAsync(
        DbConnection dbConnection,
        OutboxMessageConsumer outboxMessageConsumer,
        CancellationToken cancellationToken)
    {
        const string sql =
        """
            INSERT INTO [pricing].OutboxMessageConsumers(OutboxMessageId, Name)
            VALUES (@OutboxMessageId, @Name)
        """;

        await dbConnection.ExecuteAsync(new CommandDefinition(sql, outboxMessageConsumer, cancellationToken: cancellationToken));
    }
}
