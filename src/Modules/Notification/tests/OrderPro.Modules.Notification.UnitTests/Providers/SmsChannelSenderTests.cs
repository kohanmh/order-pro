using OrderPro.BuildingBlocks.Domain;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.Infrastructure.Channels;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Notification.UnitTests.Providers;

public sealed class SmsChannelSenderTests
{
    [Fact]
    public async Task Changing_the_runtime_setting_switches_the_next_send_without_recreating_the_sender()
    {
        var settings = new MutableSettings();
        var fava = new ProviderStub("fava");
        var ghasedak = new ProviderStub("ghasedak");
        SmsChannelSender sender = CreateSender(settings, [fava, ghasedak]);

        await sender.SendAsync(CreateDelivery(), TestContext.Current.CancellationToken);
        Assert.Equal(1, fava.Calls);
        Assert.Equal(0, ghasedak.Calls);
        Assert.Equal("SMS_PROVIDER", settings.RequestedKey);

        settings.Provider = "ghasedak";
        await sender.SendAsync(CreateDelivery(), TestContext.Current.CancellationToken);
        Assert.Equal(1, fava.Calls);
        Assert.Equal(1, ghasedak.Calls);
    }

    [Theory]
    [InlineData(ProviderOutcome.Failed)]
    [InlineData(ProviderOutcome.Retry)]
    public async Task Provider_failure_never_falls_back_to_the_other_provider(ProviderOutcome outcome)
    {
        var fava = new ProviderStub("fava", outcome);
        var ghasedak = new ProviderStub("ghasedak");
        SmsChannelSender sender = CreateSender(new MutableSettings(), [fava, ghasedak]);

        ChannelSendResult result = await sender.SendAsync(CreateDelivery(), TestContext.Current.CancellationToken);

        Assert.Equal(outcome, result.Outcome);
        Assert.Equal(1, fava.Calls);
        Assert.Equal(0, ghasedak.Calls);
    }

    [Fact]
    public async Task Unsupported_setting_does_not_send()
    {
        var fava = new ProviderStub("fava");
        var settings = new MutableSettings { Provider = "unsupported" };
        SmsChannelSender sender = CreateSender(settings, [fava]);

        ChannelSendResult result = await sender.SendAsync(CreateDelivery(), TestContext.Current.CancellationToken);

        Assert.Equal(ProviderOutcome.Failed, result.Outcome);
        Assert.Equal(0, fava.Calls);
    }

    [Fact]
    public async Task Missing_runtime_setting_uses_the_configured_provider()
    {
        var settings = new MutableSettings { Provider = null };
        var fava = new ProviderStub("fava");
        var ghasedak = new ProviderStub("ghasedak");
        SmsChannelSender sender = CreateSender(settings, [fava, ghasedak], "ghasedak");

        ChannelSendResult result = await sender.SendAsync(CreateDelivery(), TestContext.Current.CancellationToken);

        Assert.Equal(ProviderOutcome.Sent, result.Outcome);
        Assert.Equal(0, fava.Calls);
        Assert.Equal(1, ghasedak.Calls);
    }

    private static SmsChannelSender CreateSender(IIdentityApi identity, ISmsProviderSender[] providers, string fallback = "fava") =>
        new(identity, Options.Create(new SmsOptions { Provider = fallback }), providers, NullLogger<SmsChannelSender>.Instance);

    private static Delivery CreateDelivery() => Delivery.Create(NotificationChannel.Sms, null, null,
        "09123456789", "{}", "synthetic", Guid.NewGuid().ToString("N"),
        new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc), NotificationPurpose.Transactional).Value;

    private sealed class MutableSettings : IIdentityApi
    {
        public string? Provider { get; set; } = "fava";
        public string? RequestedKey { get; private set; }
        public Task<Result<IdentityProductCategoryGrant>> GetUserProductCategoryGrantAsync(Guid userId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Product grants are not used by SMS dispatch.");

        public Task<string> GetStringRuntimeSettingAsync(string key, string fallback, CancellationToken cancellationToken = default)
        {
            RequestedKey = key;
            return Task.FromResult(Provider ?? fallback);
        }
    }

    private sealed class ProviderStub(string provider, ProviderOutcome outcome = ProviderOutcome.Sent) : ISmsProviderSender
    {
        public string Provider => provider;
        public NotificationChannel Channel => NotificationChannel.Sms;
        public int Calls { get; private set; }
        public Task<ChannelSendResult> SendAsync(Delivery delivery, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new ChannelSendResult(outcome));
        }
    }
}
