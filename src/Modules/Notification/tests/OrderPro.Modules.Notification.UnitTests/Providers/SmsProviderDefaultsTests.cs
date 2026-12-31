using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Notification.Bootstrapper;

namespace OrderPro.Modules.Notification.UnitTests.Providers;

public sealed class SmsProviderDefaultsTests
{
    [Theory]
    [InlineData("fava", null, "fava")]
    [InlineData("ghasedak", null, "ghasedak")]
    [InlineData("fava", "ghasedak", "ghasedak")]
    public void Notification_owns_the_provider_default_exposed_to_generic_settings(
        string configured, string? runtimeDefault, string expected)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=fixture;User ID=reader;Password=unused",
            ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=fixture;Integrated Security=true",
            ["Notification:Sms:Provider"] = configured,
            ["RuntimeSettings:SMS_PROVIDER"] = runtimeDefault
        }).Build();
        var services = new ServiceCollection();

        services.AddNotificationModule(configuration);

        Assert.Equal(expected, configuration["RuntimeSettings:SMS_PROVIDER"]);
    }
}
