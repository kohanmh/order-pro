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
        string jobName = typeof(ExtractEtlJob).FullName!;

        options
            .AddJob<ExtractEtlJob>(configure => configure.WithIdentity(jobName))
            .AddTrigger(configure =>
                configure
                    .ForJob(jobName)
                    .WithSimpleSchedule(schedule =>
                        schedule.WithIntervalInSeconds(_extractOptions.IntervalInSeconds).RepeatForever()));
    }
}
