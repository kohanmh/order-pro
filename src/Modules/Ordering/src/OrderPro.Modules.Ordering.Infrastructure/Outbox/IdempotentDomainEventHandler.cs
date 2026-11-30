using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Outbox;

internal sealed class IdempotentDomainEventHandler<TDomainEvent>(
    IDomainEventHandler<TDomainEvent> decorated,
    OrderingDbContext orderingContext)
    : DomainEventHandler<TDomainEvent>
    where TDomainEvent : IDomainEvent
{
    public override async Task Handle(TDomainEvent domainEvent, CancellationToken cancellationToken = default)
    {
        await orderingContext.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            DbConnection connection = orderingContext.Database.GetDbConnection();
            var outboxMessageConsumer = new OutboxMessageConsumer(domainEvent.Id, decorated.GetType().Name);

            if (await OutboxConsumerExistsAsync(connection, outboxMessageConsumer))
            {
                return;
            }

            await decorated.Handle(domainEvent, cancellationToken);

            await InsertOutboxConsumerAsync(connection, outboxMessageConsumer);
        }
        finally
        {
            await orderingContext.Database.CloseConnectionAsync();
        }
    }

    private static async Task<bool> OutboxConsumerExistsAsync(
        DbConnection dbConnection,
        OutboxMessageConsumer outboxMessageConsumer)
    {
        const string sql =
        """
            SELECT CASE WHEN EXISTS (
                SELECT 1
                FROM [ordering].[OutboxMessageConsumers]
                WHERE OutboxMessageId = @OutboxMessageId
                AND Name = @Name
            )
            THEN CAST(1 AS bit)
            ELSE CAST(0 AS bit)
            END
        """;

        return await dbConnection.ExecuteScalarAsync<bool>(sql, outboxMessageConsumer);
    }

    private static async Task InsertOutboxConsumerAsync(
        DbConnection dbConnection,
        OutboxMessageConsumer outboxMessageConsumer)
    {
        const string sql =
        """
            INSERT INTO [ordering].OutboxMessageConsumers(OutboxMessageId, Name)
            VALUES (@OutboxMessageId, @Name)
        """;

        await dbConnection.ExecuteAsync(sql, outboxMessageConsumer);
    }
}
