using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.ProcessDueDeliveries;
using Quartz;

namespace OrderPro.Modules.Notification.Infrastructure.DeliveryJobs;

[DisallowConcurrentExecution]
internal sealed class ProcessDeliveriesJob(
    ISender sender,
    IOptions<DeliveryJobOptions> options,
    ILogger<ProcessDeliveriesJob> logger) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        logger.LogInformation("Notification - processing due deliveries");
        await sender.Send(new ProcessDueDeliveriesCommand(options.Value.BatchSize), context.CancellationToken);
    }
}
