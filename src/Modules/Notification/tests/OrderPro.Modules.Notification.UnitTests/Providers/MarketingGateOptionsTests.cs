using OrderPro.Modules.Notification.Infrastructure.Channels;

namespace OrderPro.Modules.Notification.UnitTests.Providers;

public sealed class MarketingGateOptionsTests
{
    [Theory]
    [InlineData("", "fixture-key", false)]
    [InlineData("https://fixture.invalid", "", false)]
    [InlineData("file:///fixture", "fixture-key", false)]
    [InlineData("https://fixture.invalid", "fixture-key", true)]
    public void Legacy_opt_in_preserves_fail_closed_configuration(string configuredValue, string key, bool configured)
    {
        var options = new MarketingGateOptions { BaseUrl = configuredValue, InternalApiKey = key };
        Assert.Equal(configured, options.IsConfigured);
    }
}
