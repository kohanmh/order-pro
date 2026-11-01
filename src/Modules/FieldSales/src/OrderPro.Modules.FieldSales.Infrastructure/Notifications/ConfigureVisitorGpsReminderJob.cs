using Microsoft.Extensions.Options;
using Quartz;

namespace OrderPro.Modules.FieldSales.Infrastructure.Notifications;

internal sealed class ConfigureVisitorGpsReminderJob(IOptions<VisitorGpsReminderOptions> options)
    : IConfigureOptions<QuartzOptions>
{
    public void Configure(QuartzOptions quartz)
    {
        string jobName = typeof(VisitorGpsReminderJob).FullName!;
        quartz
            .AddJob<VisitorGpsReminderJob>(configure => configure.WithIdentity(jobName))
            .AddTrigger(configure =>
                configure
                    .ForJob(jobName)
                    .WithSimpleSchedule(schedule =>
                        schedule
                            .WithIntervalInSeconds(Math.Max(30, options.Value.SchedulerIntervalSeconds))
                            .RepeatForever()));
    }
}
