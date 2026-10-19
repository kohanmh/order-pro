using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Assistant.Application.Retention.Commands.RunAssistantRetention;
using Quartz;

namespace OrderPro.Modules.Assistant.Infrastructure.Jobs;

[DisallowConcurrentExecution]
internal sealed class AssistantRetentionJob(
    ISender sender,
    ILogger<AssistantRetentionJob> logger) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        logger.LogInformation("Assistant - running retention and lease recovery");
        await sender.Send(new RunAssistantRetentionCommand(), context.CancellationToken);
    }
}
