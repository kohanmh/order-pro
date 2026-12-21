using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using MassTransit;
using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;

internal sealed class ModuleInboxConsumerDefinition<TDbContext, TUnitOfWork, T> : ConsumerDefinition<ModuleInboxConsumer<TDbContext, TUnitOfWork, T>>
    where TDbContext : DbContext
    where TUnitOfWork : class, ICommandUnitOfWork
    where T : class, IIntegrationEvent
{
    protected override void ConfigureConsumer(
        IReceiveEndpointConfigurator endpointConfigurator,
        IConsumerConfigurator<ModuleInboxConsumer<TDbContext, TUnitOfWork, T>> consumerConfigurator,
        IRegistrationContext context) =>
        endpointConfigurator.UseEntityFrameworkOutbox<TDbContext>(context);
}
