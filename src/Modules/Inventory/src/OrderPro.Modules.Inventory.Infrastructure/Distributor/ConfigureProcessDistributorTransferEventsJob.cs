using Microsoft.Extensions.Options;
using Quartz;

namespace OrderPro.Modules.Inventory.Infrastructure.Distributor;

internal sealed class ConfigureProcessDistributorTransferEventsJob : IConfigureOptions<QuartzOptions>
{
    public void Configure(QuartzOptions options)
    {
        string jobName = typeof(ProcessDistributorTransferEventsJob).FullName!;
        options
            .AddJob<ProcessDistributorTransferEventsJob>(configure => configure.WithIdentity(jobName))
            .AddTrigger(configure =>
                configure
                    .ForJob(jobName)
                    .WithSimpleSchedule(schedule =>
                        schedule.WithIntervalInSeconds(10).RepeatForever()));
    }
}
