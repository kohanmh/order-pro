using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.Modules.Customers.Infrastructure.Outbox;

internal sealed class IdempotentDomainEventHandler<TDomainEvent>(
    IDomainEventHandler<TDomainEvent> decorated,
    [FromKeyedServices(typeof(CustomersWriteModule))] IDbConnectionFactory dbConnectionFactory)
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

    private static async Task<bool> OutboxConsumerExistsAsync(
        DbConnection dbConnection,
        OutboxMessageConsumer outboxMessageConsumer,
        CancellationToken cancellationToken)
    {
        const string sql =
        """
            SELECT CASE WHEN EXISTS (
                SELECT 1
                FROM [customers].[OutboxMessageConsumers]
                WHERE OutboxMessageId = @OutboxMessageId
                AND Name = @Name
            )
            THEN CAST(1 AS bit)
            ELSE CAST(0 AS bit)
            END
        """;

        return await dbConnection.ExecuteScalarAsync<bool>(new CommandDefinition(sql, outboxMessageConsumer, cancellationToken: cancellationToken));
    }

    private static async Task InsertOutboxConsumerAsync(
        DbConnection dbConnection,
        OutboxMessageConsumer outboxMessageConsumer,
        CancellationToken cancellationToken)
    {
        const string sql =
        """
            INSERT INTO [customers].OutboxMessageConsumers(OutboxMessageId, Name)
            VALUES (@OutboxMessageId, @Name)
        """;

        await dbConnection.ExecuteAsync(new CommandDefinition(sql, outboxMessageConsumer, cancellationToken: cancellationToken));
    }
}
