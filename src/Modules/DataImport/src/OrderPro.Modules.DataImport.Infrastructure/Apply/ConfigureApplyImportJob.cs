using Microsoft.Extensions.Options;
using Quartz;

namespace OrderPro.Modules.DataImport.Infrastructure.Apply;

internal sealed class ConfigureApplyImportJob(IOptions<ApplyOptions> applyOptions)
    : IConfigureOptions<QuartzOptions>
{
    private readonly ApplyOptions _applyOptions = applyOptions.Value;

    public void Configure(QuartzOptions options)
    {
        if (!_applyOptions.Enabled)
        {
            return;
        }

        string jobName = typeof(ApplyImportJob).FullName!;
        int interval = _applyOptions.IntervalInSeconds <= 0 ? 60 : _applyOptions.IntervalInSeconds;

        options
            .AddJob<ApplyImportJob>(configure => configure.WithIdentity(jobName))
            .AddTrigger(configure =>
                configure
                    .ForJob(jobName)
                    .WithSimpleSchedule(schedule =>
                        schedule.WithIntervalInSeconds(interval).RepeatForever()));
    }
}
