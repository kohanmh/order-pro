using Microsoft.Extensions.Configuration;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Catalog.Infrastructure;
using OrderPro.Modules.Engagement.Infrastructure;
using OrderPro.Modules.Finance.Infrastructure;
using OrderPro.Modules.Identity.Infrastructure;
using OrderPro.Modules.Inventory.Infrastructure;
using OrderPro.Modules.Notification.Infrastructure;
using OrderPro.Modules.Ordering.Infrastructure;
using OrderPro.Modules.Pricing.Infrastructure;
using CustomersInfrastructure = OrderPro.Modules.Customers.Infrastructure.DependencyInjection;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class ModuleMessagingConfigurationTests
{
    // Frozen pre-refactor defaults and provider-owned compatibility errors.
    public static TheoryData<string, int, int, int> Profiles => new()
    {
        { "Catalog", 50, 5_000, 12 }, { "Customers", 32, 1_000, 12 },
        { "Engagement", 32, 1_000, 12 }, { "Finance", 50, 5_000, 12 },
        { "Identity", 20, 15_000, 12 }, { "Inventory", 50, 5_000, 12 },
        { "Notification", 50, 5_000, 12 }, { "Ordering", 50, 5_000, 10 },
        { "Pricing", 50, 5_000, 12 }
    };

    private static readonly Dictionary<string, string> ModeErrors = new(StringComparer.Ordinal)
    {
        ["Catalog"] = "Catalog requires Unified messaging. Retired messaging modes and legacy receipt reads cannot be enabled.",
        ["Customers"] = "Customers requires Unified messaging. Retired messaging modes and legacy receipt reads cannot be enabled.",
        ["Engagement"] = "Engagement requires Unified messaging. Migrate legacy Outbox and Inbox settings first.",
        ["Identity"] = "Identity requires Unified messaging. Migrate legacy Outbox and Inbox settings first.",
        ["Inventory"] = "Inventory requires Unified messaging.",
        ["Ordering"] = "Ordering requires Unified messaging settings. Migrate legacy Inbox/Outbox options.",
        ["Pricing"] = "Pricing requires Unified messaging."
    };

    [Theory]
    [MemberData(nameof(Profiles))]
    public void Default_and_explicit_unified_values_match_each_existing_profile(string module, int batch, int poll, int attempts)
    {
        using var configuration = new ConfigurationManager();
        ModuleMessagingOptions baseline = Read(module, configuration);
        Assert.Equal(batch, baseline.Delivery.BatchSize);
        Assert.Equal(poll, baseline.Delivery.PollMilliseconds);
        Assert.Equal(attempts, baseline.Delivery.MaxAttempts);
        Assert.Equal(60, baseline.ConfirmationTimeoutSeconds);
        Assert.Equal(6, baseline.ConfirmationRetryLimit);
        Assert.False(baseline.ProcessConfirmationsOnReceive);
        Assert.Equal(1, baseline.ClaimBatchSize);
        Assert.Equal(1, baseline.ConfirmationReceiptBatchSize);
        Assert.Equal(0, baseline.ConfirmationInFlightLimit);
        Assert.Equal(0, baseline.ConfirmationInboxPriorityBurst);
        Assert.Equal(0, baseline.ConfirmationOutboxPriorityBurst);
        Assert.Null(baseline.EnvelopePrefetchCount);
        Assert.Null(baseline.EnvelopeConcurrentMessageLimit);

        string key = module + ":Messaging:Unified:";
        configuration[key + "Delivery:BatchSize"] = "45";
        configuration[key + "Delivery:PollMilliseconds"] = "1200";
        configuration[key + "Delivery:MaxAttempts"] = "8";
        configuration[key + "Delivery:PublishTimeoutSeconds"] = "12";
        configuration[key + "Delivery:LeaseSeconds"] = "55";
        configuration[key + "Delivery:InitialRetryMilliseconds"] = "350";
        configuration[key + "Delivery:MaxRetryMilliseconds"] = "6000";
        configuration[key + "Delivery:DeliveredRetentionHours"] = "24";
        configuration[key + "ConfirmationTimeoutSeconds"] = "90";
        configuration[key + "ConfirmationRetryLimit"] = "7";
        configuration[key + "ProcessConfirmationsOnReceive"] = "true";
        configuration[key + "MaximumPayloadBytes"] = "32768";
        configuration[key + "OutboxWorkerCount"] = "3";
        configuration[key + "InboxWorkerCount"] = "4";
        configuration[key + "FreshHeadStartSeconds"] = "2";
        configuration[key + "ClaimBatchSize"] = "2";
        configuration[key + "ConfirmationReceiptBatchSize"] = "3";
        configuration[key + "ConfirmationInFlightLimit"] = "2048";
        configuration[key + "ConfirmationOutboxPriorityBurst"] = "3";
        configuration[key + "ConfirmationInboxPriorityBurst"] = "2";
        configuration[key + "EnvelopePrefetchCount"] = "16";
        configuration[key + "EnvelopeConcurrentMessageLimit"] = "4";
        ModuleMessagingOptions options = Read(module, configuration);
        options.Validate();
        Assert.Equal(45, options.Delivery.BatchSize);
        Assert.Equal(1200, options.Delivery.PollMilliseconds);
        Assert.Equal(8, options.Delivery.MaxAttempts);
        Assert.Equal(12, options.Delivery.PublishTimeoutSeconds);
        Assert.Equal(55, options.Delivery.LeaseSeconds);
        Assert.Equal(350, options.Delivery.InitialRetryMilliseconds);
        Assert.Equal(6000, options.Delivery.MaxRetryMilliseconds);
        Assert.Equal(24, options.Delivery.DeliveredRetentionHours);
        Assert.Equal(90, options.ConfirmationTimeoutSeconds);
        Assert.Equal(7, options.ConfirmationRetryLimit);
        Assert.True(options.ProcessConfirmationsOnReceive);
        Assert.Equal(32768, options.MaximumPayloadBytes);
        Assert.Equal(3, options.OutboxWorkerCount);
        Assert.Equal(4, options.InboxWorkerCount);
        Assert.Equal(2, options.FreshHeadStartSeconds);
        Assert.Equal(2, options.ClaimBatchSize);
        Assert.Equal(3, options.ConfirmationReceiptBatchSize);
        Assert.Equal(2048, options.ConfirmationInFlightLimit);
        Assert.Equal(3, options.ConfirmationOutboxPriorityBurst);
        Assert.Equal(2, options.ConfirmationInboxPriorityBurst);
        Assert.Equal(16, options.EnvelopePrefetchCount);
        Assert.Equal(4, options.EnvelopeConcurrentMessageLimit);
        Assert.NotSame(baseline, options);
        Assert.NotSame(baseline.Delivery, options.Delivery);
        Assert.Equal(batch, baseline.Delivery.BatchSize);
        Assert.False(baseline.ProcessConfirmationsOnReceive);
    }

    public static TheoryData<string, string, string> RetiredModeCases
    {
        get
        {
            var cases = new TheoryData<string, string, string>();
            foreach (string module in new[] { "Catalog", "Customers", "Engagement", "Finance", "Identity", "Inventory", "Notification", "Ordering", "Pricing" })
            {
                cases.Add(module, "UseConsumerOutbox", "true");
                cases.Add(module, "TransactionalOutbox:Enabled", "true");
                cases.Add(module, "Unified:Enabled", "false");
                cases.Add(module, "Unified:ReadLegacyReceipts", "true");
            }
            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(RetiredModeCases))]
    public void Legacy_mode_guard_and_original_error_are_not_changed(string module, string suffix, string value)
    {
        using var configuration = new ConfigurationManager();
        configuration[$"{module}:Messaging:{suffix}"] = value;
        if (ModeErrors.TryGetValue(module, out string? error))
        {
            Assert.Equal(error, Assert.Throws<InvalidOperationException>(() => Read(module, configuration)).Message);
        }
        else
        {
            // Finance and Notification did not reject these flags at the options-loader boundary.
            Assert.NotNull(Read(module, configuration));
        }
    }

    [Theory]
    [InlineData("Catalog", "Inbox", "Move Catalog:Inbox settings to Catalog:Messaging:Unified:Delivery before startup.")]
    [InlineData("Inventory", "Inbox", "Migrate Inventory legacy Inbox/Outbox to Inventory:Messaging:Unified:Delivery.")]
    [InlineData("Inventory", "Outbox", "Migrate Inventory legacy Inbox/Outbox to Inventory:Messaging:Unified:Delivery.")]
    [InlineData("Pricing", "Outbox", "Migrate Pricing:Outbox settings to Pricing:Messaging:Unified:Delivery.")]
    public void Legacy_delivery_keys_require_their_individual_replacements(string module, string section, string error)
    {
        using var configuration = new ConfigurationManager();
        configuration[$"{module}:{section}:BatchSize"] = "19";
        configuration[$"{module}:{section}:IntervalInSeconds"] = "13";
        Assert.Equal(error, Assert.Throws<InvalidOperationException>(() => Read(module, configuration)).Message);
        configuration[$"{module}:Messaging:Unified:Delivery:BatchSize"] = "37";
        Assert.Equal(error, Assert.Throws<InvalidOperationException>(() => Read(module, configuration)).Message);
        configuration[$"{module}:Messaging:Unified:Delivery:PollMilliseconds"] = "6600";
        ModuleMessagingOptions options = Read(module, configuration);
        Assert.Equal(37, options.Delivery.BatchSize);
        Assert.Equal(6600, options.Delivery.PollMilliseconds);
    }

    [Theory]
    [InlineData("Identity", "Inbox")]
    [InlineData("Identity", "Outbox")]
    [InlineData("Engagement", "Inbox")]
    [InlineData("Engagement", "Outbox")]
    [InlineData("Ordering", "Inbox")]
    [InlineData("Ordering", "Outbox")]
    public void Strict_profiles_reject_even_unrelated_legacy_section_values(string module, string section)
    {
        using var configuration = new ConfigurationManager();
        configuration[$"{module}:{section}:Unrelated"] = "value";
        configuration[$"{module}:Messaging:Unified:Delivery:BatchSize"] = "47";
        Assert.Equal(ModeErrors[module], Assert.Throws<InvalidOperationException>(() => Read(module, configuration)).Message);
    }

    [Theory]
    [InlineData("Catalog", "Outbox")]
    [InlineData("Pricing", "Inbox")]
    [InlineData("Customers", "Inbox")]
    [InlineData("Customers", "Outbox")]
    [InlineData("Finance", "Inbox")]
    [InlineData("Finance", "Outbox")]
    [InlineData("Notification", "Outbox")]
    public void Previously_ignored_legacy_delivery_sections_remain_ignored(string module, string section)
    {
        using var configuration = new ConfigurationManager();
        configuration[$"{module}:{section}:BatchSize"] = "17";
        configuration[$"{module}:{section}:IntervalInSeconds"] = "12";
        ModuleMessagingOptions options = Read(module, configuration);
        Assert.Equal(module == "Customers" ? 32 : 50, options.Delivery.BatchSize);
        Assert.Equal(module == "Customers" ? 1000 : 5000, options.Delivery.PollMilliseconds);
    }

    [Fact]
    public void Notification_legacy_inbox_fallback_and_unified_override_are_preserved()
    {
        using var configuration = new ConfigurationManager();
        configuration["Notification:Inbox:BatchSize"] = "19";
        configuration["Notification:Inbox:IntervalInSeconds"] = "13";
        ModuleMessagingOptions fallback = Read("Notification", configuration);
        Assert.Equal(19, fallback.Delivery.BatchSize);
        Assert.Equal(13_000, fallback.Delivery.PollMilliseconds);
        configuration["Notification:Messaging:Unified:Delivery:BatchSize"] = "42";
        Assert.Equal(42, Read("Notification", configuration).Delivery.BatchSize);
        Assert.Equal(13_000, Read("Notification", configuration).Delivery.PollMilliseconds);
        configuration["Notification:Messaging:Unified:Delivery:PollMilliseconds"] = "1200";
        Assert.Equal(1200, Read("Notification", configuration).Delivery.PollMilliseconds);
    }

    private static ModuleMessagingOptions Read(string module, IConfiguration configuration) => module switch
    {
        "Catalog" => CatalogInfrastructure.GetCatalogMessagingOptions(configuration),
        "Customers" => CustomersInfrastructure.GetCustomersMessagingOptions(configuration),
        "Engagement" => EngagementInfrastructure.GetMessagingOptions(configuration),
        "Finance" => FinanceInfrastructure.GetMessagingOptions(configuration),
        "Identity" => IdentityInfrastructure.GetMessagingOptions(configuration),
        "Inventory" => InventoryInfrastructure.GetInventoryMessagingOptions(configuration),
        "Notification" => NotificationInfrastructure.MessagingOptions(configuration),
        "Ordering" => OrderingInfrastructure.GetOrderingMessagingOptions(configuration),
        "Pricing" => PricingInfrastructure.GetPricingMessagingOptions(configuration),
        _ => throw new ArgumentOutOfRangeException(nameof(module))
    };
}
