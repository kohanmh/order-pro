using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.Api.Extensions;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.Modules.DataImport.Infrastructure.Database;
using Quartz;
using Quartz.Impl.Matchers;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class ModuleQuartzRegistrationTests
{
    // Frozen pre-refactor job names, not inferred from configurator type names.
    private static readonly (string Name, int DefaultSeconds, int CustomSeconds)[] ExpectedJobs =
    [
        ("OrderPro.Modules.Assistant.Infrastructure.Jobs.AssistantRetentionJob", 300, 30),
        ("OrderPro.Modules.DataImport.Infrastructure.Apply.ApplyImportJob", 15, 60),
        ("OrderPro.Modules.DataImport.Infrastructure.Extract.ExtractEtlJob", 86400, 121),
        ("OrderPro.Modules.FieldSales.Infrastructure.Notifications.VisitorGpsReminderJob", 60, 30),
        ("OrderPro.Modules.Inventory.Infrastructure.Distributor.ProcessDistributorTransferEventsJob", 10, 10),
        ("OrderPro.Modules.Notification.Infrastructure.DeliveryJobs.ProcessDeliveriesJob", 15, 5),
        ("OrderPro.Modules.Ordering.Infrastructure.Outbox.ReconcileDiscountReservationsJob", 300, 300)
    ];

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Actual_quartz_scheduler_preserves_existing_jobs_schedules_and_enable_switches(bool custom, bool disableDataImport)
    {
        using var configuration = new ConfigurationManager();
        configuration["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=test;User ID=fixture_read;Password=unused";
        configuration["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true";
        if (custom)
        {
            configuration["Assistant:Retention:IntervalInSeconds"] = "1";
            configuration["DataImport:Apply:IntervalInSeconds"] = "0";
            configuration["DataImport:Extract:IntervalInSeconds"] = "121";
            configuration["FieldSales:GpsReminder:SchedulerIntervalSeconds"] = "1";
            configuration["Notification:Delivery:IntervalInSeconds"] = "1";
        }

        if (disableDataImport)
        {
            configuration["DataImport:Apply:Enabled"] = "false";
            configuration["DataImport:Extract:Enabled"] = "false";
        }

        IServiceCollection services = new ServiceCollection().AddLogging();
        // Quartz caches its logging provider across scheduler instances; use a non-disposable shared fixture logger.
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton<IConfiguration>(configuration);
        string schedulerName = $"module-quartz-test-{Guid.NewGuid():N}";
        services.AddQuartz(quartz =>
        {
            quartz.SchedulerId = schedulerName;
            quartz.SchedulerName = schedulerName;
            quartz.UseInMemoryStore();
        });
        IModuleBootstrapper[] modules = ModuleRegistrationExtensions.DiscoverModules();
        services.AddOrderProModules(modules, module => configuration.ForModule(module.Name));

        // Idempotent discovery must not add a second descriptor for either DataImport configurator.
        services.AddModuleQuartzJobs<DataImportDbContext>();
        ServiceDescriptor[] configurations = [.. services.Where(descriptor =>
            descriptor.ServiceType == typeof(IConfigureOptions<QuartzOptions>)
            && descriptor.ImplementationType?.Assembly.GetName().Name?.StartsWith("OrderPro.Modules.", StringComparison.Ordinal) == true)];
        Assert.Equal(7, configurations.Length);
        Assert.Equal(7, configurations.Select(descriptor => descriptor.ImplementationType).Distinct().Count());
        Assert.All(configurations, descriptor => Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime));

        await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        IScheduler scheduler = await provider.GetRequiredService<ISchedulerFactory>().GetScheduler(TestContext.Current.CancellationToken);
        CancellationToken ct = TestContext.Current.CancellationToken;
        try
        {
            Assert.False(scheduler.IsStarted); // Real RAM scheduler; never execute business jobs.
            (string Name, int DefaultSeconds, int CustomSeconds)[] expected = [.. ExpectedJobs.Where(job =>
                !disableDataImport || !job.Name.StartsWith("OrderPro.Modules.DataImport.", StringComparison.Ordinal))];
            IReadOnlyCollection<JobKey> keys = await scheduler.GetJobKeys(GroupMatcher<JobKey>.AnyGroup(), ct);
            Assert.Equal(expected.Select(job => job.Name).OrderBy(name => name, StringComparer.Ordinal),
                keys.Select(key => key.Name).OrderBy(name => name, StringComparer.Ordinal));
            Assert.Equal(expected.Length, (await scheduler.GetTriggerKeys(GroupMatcher<TriggerKey>.AnyGroup(), ct)).Count);

            foreach ((string name, int defaultSeconds, int customSeconds) in expected)
            {
                JobKey key = new(name);
                IJobDetail? detail = await scheduler.GetJobDetail(key, ct);
                Assert.NotNull(detail);
                Assert.Equal(name, detail.JobType.FullName);
                Assert.True(detail.ConcurrentExecutionDisallowed);
                ISimpleTrigger trigger = Assert.IsAssignableFrom<ISimpleTrigger>(Assert.Single(await scheduler.GetTriggersOfJob(key, ct)));
                Assert.Equal(key, trigger.JobKey);
                Assert.Equal(TimeSpan.FromSeconds(custom ? customSeconds : defaultSeconds), trigger.RepeatInterval);
                Assert.Equal(SimpleTriggerImplRepeatIndefinitely, trigger.RepeatCount);
            }
        }
        finally
        {
            await scheduler.Shutdown(waitForJobsToComplete: false, cancellationToken: CancellationToken.None);
        }
    }

    private const int SimpleTriggerImplRepeatIndefinitely = -1;
}
