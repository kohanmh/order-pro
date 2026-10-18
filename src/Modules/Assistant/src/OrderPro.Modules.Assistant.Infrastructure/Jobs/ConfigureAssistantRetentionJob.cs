using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Quartz;

namespace OrderPro.Modules.Assistant.Infrastructure.Jobs;

internal sealed class ConfigureAssistantRetentionJob(IConfiguration configuration) : IConfigureOptions<QuartzOptions>
{
    public void Configure(QuartzOptions quartz)
    {
        string jobName = typeof(AssistantRetentionJob).FullName!;
        int intervalSeconds = 300;
        string? raw = configuration["Assistant:Retention:IntervalInSeconds"];
        if (int.TryParse(raw, out int parsed))
        {
            intervalSeconds = parsed;
        }
        quartz
            .AddJob<AssistantRetentionJob>(configure => configure.WithIdentity(jobName))
            .AddTrigger(configure =>
                configure
                    .ForJob(jobName)
                    .WithSimpleSchedule(schedule =>
                        schedule.WithIntervalInSeconds(Math.Max(30, intervalSeconds)).RepeatForever()));
    }
}
