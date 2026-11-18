using Microsoft.Extensions.Options;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Configuration;
using Quartz;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract;

internal sealed class ConfigureExtractEtlJob(IOptions<ExtractOptions> extractOptions)
    : IConfigureOptions<QuartzOptions>
{
    private readonly ExtractOptions _extractOptions = extractOptions.Value;

    public void Configure(QuartzOptions options)
    {
        if (!_extractOptions.Enabled)
        {
            return;
        }

        string jobName = typeof(ExtractEtlJob).FullName!;
        int interval = _extractOptions.IntervalInSeconds <= 0 ? 86400 : _extractOptions.IntervalInSeconds;

        options
            .AddJob<ExtractEtlJob>(configure => configure.WithIdentity(jobName))
            .AddTrigger(configure =>
                configure
                    .ForJob(jobName)
                    .WithSimpleSchedule(schedule =>
                        schedule.WithIntervalInSeconds(interval).RepeatForever()));
    }
}
