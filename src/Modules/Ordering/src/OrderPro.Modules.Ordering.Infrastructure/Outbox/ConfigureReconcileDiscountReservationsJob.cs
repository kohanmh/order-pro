using Microsoft.Extensions.Options;
using Quartz;

namespace OrderPro.Modules.Ordering.Infrastructure.Outbox;

internal sealed class ConfigureReconcileDiscountReservationsJob : IConfigureOptions<QuartzOptions>
{
    public void Configure(QuartzOptions options)
    {
        string jobName = typeof(ReconcileDiscountReservationsJob).FullName!;
        options
            .AddJob<ReconcileDiscountReservationsJob>(configure => configure.WithIdentity(jobName))
            .AddTrigger(configure => configure.ForJob(jobName)
                .WithSimpleSchedule(schedule => schedule.WithIntervalInMinutes(5).RepeatForever()));
    }
}
