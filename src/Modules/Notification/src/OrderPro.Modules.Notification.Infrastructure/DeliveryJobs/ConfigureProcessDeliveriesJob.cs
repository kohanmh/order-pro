using Microsoft.Extensions.Options;
using Quartz;

namespace OrderPro.Modules.Notification.Infrastructure.DeliveryJobs;

internal sealed class ConfigureProcessDeliveriesJob(IOptions<DeliveryJobOptions> options) : IConfigureOptions<QuartzOptions>
{
    public void Configure(QuartzOptions quartz)
    {
        string jobName = typeof(ProcessDeliveriesJob).FullName!;
        quartz
            .AddJob<ProcessDeliveriesJob>(configure => configure.WithIdentity(jobName))
            .AddTrigger(configure =>
                configure
                    .ForJob(jobName)
                    .WithSimpleSchedule(schedule =>
                        schedule.WithIntervalInSeconds(Math.Max(5, options.Value.IntervalInSeconds)).RepeatForever()));
    }
}
