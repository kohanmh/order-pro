using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Identity.Application.Abstractions.Otps;
using OrderPro.Modules.Identity.Infrastructure;
using OrderPro.Modules.Notification.Infrastructure;
using OrderPro.Modules.Pricing.Infrastructure;

namespace OrderPro.ArchitectureTests.Http;

public sealed class SmsHttpClientRegistrationTests
{
    [Theory]
    [InlineData("Notification.Ghasedak", "/otp", HttpStatusCode.OK)]
    [InlineData("Notification.Ghasedak", "/sms", HttpStatusCode.BadGateway)]
    [InlineData("Notification.Fava", "/sms/send/1tn", HttpStatusCode.OK)]
    public async Task Slow_sms_posts_are_sent_once_after_all_module_registrations(
        string clientName, string path, HttpStatusCode status)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=unused;User ID=fixture_read;Password=unused",
                ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=unused;Integrated Security=true",
                ["Customers:Vendors:BaseUrl"] = "https://synthetic.invalid/",
                ["Customers:Ordering:BaseUrl"] = "https://synthetic.invalid/",
                ["Pricing:Ordering:BaseUrl"] = "https://synthetic.invalid/"
            }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        // The leak used to affect clients regardless of module registration order.
        services.AddIdentityModule(configuration);
        services.AddNotificationModule(configuration);
        services.AddCustomersModule(configuration);
        services.AddPricingModule(configuration);
        using var transport = new SlowTransport(status);
        services.AddHttpClient(clientName).ConfigurePrimaryHttpMessageHandler(() => transport);
        await using ServiceProvider provider = services.BuildServiceProvider();
        using HttpClient client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(clientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("https://synthetic.invalid" + path))
        {
            Content = new StringContent("synthetic")
        };

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(1, transport.RequestCount);
    }

    private sealed class SlowTransport(HttpStatusCode status) : HttpMessageHandler
    {
        private int requestCount;
        public int RequestCount => Volatile.Read(ref requestCount);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref requestCount);
            // Exceeds both leaked 2-second hedging delays; never contacts a network.
            await Task.Delay(TimeSpan.FromSeconds(6), cancellationToken);
            return new HttpResponseMessage(status);
        }
    }
}
