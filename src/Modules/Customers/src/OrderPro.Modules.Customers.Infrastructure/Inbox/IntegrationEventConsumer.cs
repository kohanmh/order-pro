using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Serialization;
using MassTransit;
using Newtonsoft.Json;

namespace OrderPro.Modules.Customers.Infrastructure.Inbox;

internal sealed class IntegrationEventConsumer<TIntegrationEvent>(
    [FromKeyedServices(typeof(CustomersWriteModule))] IDbConnectionFactory dbConnectionFactory)
    : IConsumer<TIntegrationEvent>
    where TIntegrationEvent : IntegrationEvent
{
    public async Task Consume(ConsumeContext<TIntegrationEvent> context)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(context.CancellationToken);

        TIntegrationEvent integrationEvent = context.Message;

        var inboxMessage = new InboxMessage
        {
            Id = integrationEvent.Id,
            Type = integrationEvent.GetType().Name,
            Content = JsonConvert.SerializeObject(integrationEvent, SerializerSettings.Instance),
            OccurredOnUtc = integrationEvent.OccurredOnUtc
        };

        const string sql =
        """
            INSERT INTO [customers].InboxMessages(Id, Type, Content, OccurredOnUtc)
            VALUES (@Id, @Type, @Content, @OccurredOnUtc)
        """;

        await connection.ExecuteAsync(new CommandDefinition(sql, inboxMessage, cancellationToken: context.CancellationToken));
    }
}
