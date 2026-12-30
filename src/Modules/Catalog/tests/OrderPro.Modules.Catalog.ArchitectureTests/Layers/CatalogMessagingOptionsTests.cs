using Microsoft.Extensions.Configuration;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Catalog.Infrastructure;

namespace OrderPro.Modules.Catalog.ArchitectureTests.Layers;

public sealed class CatalogMessagingOptionsTests
{
    [Fact]
    public void Unified_settings_bind_worker_and_envelope_options_with_migrated_legacy_keys()
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Catalog:Inbox:BatchSize"] = "20",
            ["Catalog:Inbox:IntervalInSeconds"] = "15",
            ["Catalog:Messaging:Unified:Delivery:BatchSize"] = "35",
            ["Catalog:Messaging:Unified:Delivery:PollMilliseconds"] = "15000",
            ["Catalog:Messaging:Unified:Delivery:MaxAttempts"] = "7",
            ["Catalog:Messaging:Unified:InboxWorkerCount"] = "2",
            ["Catalog:Messaging:Unified:EnvelopePrefetchCount"] = "16",
            ["Catalog:Messaging:Unified:EnvelopeConcurrentMessageLimit"] = "4"
        }).Build();

        ModuleMessagingOptions options = CatalogInfrastructure.GetCatalogMessagingOptions(configuration);
        Assert.Equal(35, options.Delivery.BatchSize);
        Assert.Equal(15_000, options.Delivery.PollMilliseconds);
        Assert.Equal(7, options.Delivery.MaxAttempts);
        Assert.Equal(2, options.InboxWorkerCount);
        Assert.Equal(16, options.EnvelopePrefetchCount);
        Assert.Equal(4, options.EnvelopeConcurrentMessageLimit);
    }

    [Fact]
    public void Unmigrated_legacy_inbox_keys_are_rejected_and_defaults_are_preserved()
    {
        IConfiguration empty = new ConfigurationBuilder().Build();
        ModuleMessagingOptions defaults = CatalogInfrastructure.GetCatalogMessagingOptions(empty);
        Assert.Equal(50, defaults.Delivery.BatchSize);
        Assert.Equal(5_000, defaults.Delivery.PollMilliseconds);
        IConfiguration old = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Catalog:Inbox:IntervalInSeconds"] = "15"
        }).Build();
        Assert.Throws<InvalidOperationException>(() => CatalogInfrastructure.GetCatalogMessagingOptions(old));
    }
    [Theory]
    [InlineData("UseConsumerOutbox", "true")]
    [InlineData("TransactionalOutbox:Enabled", "true")]
    [InlineData("Unified:Enabled", "false")]
    [InlineData("Unified:ReadLegacyReceipts", "true")]
    public void Retired_messaging_modes_are_rejected(string key, string value)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { [$"Catalog:Messaging:{key}"] = value }).Build();

        Assert.Throws<InvalidOperationException>(() => CatalogInfrastructure.GetCatalogMessagingOptions(configuration));
    }
}
