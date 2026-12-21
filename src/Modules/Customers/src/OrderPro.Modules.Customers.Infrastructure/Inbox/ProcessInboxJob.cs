using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Legacy;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Identity.IntegrationEvents;
using Quartz;

namespace OrderPro.Modules.Customers.Infrastructure.Inbox;

[DisallowConcurrentExecution]
internal sealed class ProcessInboxJob(
    LegacyMessageProcessor<CustomersDbContext> processor,
    ModuleInboxHandlers<CustomersDbContext> handlerAssembly,
    IOptions<InboxOptions> options) : IJob
{
    public Task Execute(IJobExecutionContext context) => processor.ProcessInboxAsync(handlerAssembly.Assembly,
        [typeof(UserRegisteredIntegrationEvent), typeof(CustomerMobileConfirmedIntegrationEvent)],
        options.Value.BatchSize, context.CancellationToken);
}
