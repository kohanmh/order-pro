using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Stores.Queries.SuggestStoreAddress;
using OrderPro.Modules.Customers.Bootstrapper;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed class NeshanAddressLookupTests
{
    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, false)]
    public async Task Reverse_geocoding_falls_back_to_configured_settings_and_handles_provider_failure(HttpStatusCode status, bool success)
    {
        using var config = new ConfigurationManager
        {
            ["NESHAN_REVERSE_API_KEY"] = " ",
            ["NESHAN_REVERSE_URL"] = " ",
            ["Neshan:ReverseApiKey"] = "test-reverse-key",
            ["Neshan:ReverseUrl"] = "https://neshan.example.test/reverse",
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=unused;User ID=fixture_read;Password=unused",
            ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=unused;Integrated Security=true;"
        };
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddCustomersModule(config);
        services.AddHttpClient(nameof(IStoreAddressLookup)).ConfigurePrimaryHttpMessageHandler(() => new MockProvider(status));
        await using ServiceProvider provider = services.BuildServiceProvider();
        Result<string> result = await provider.GetRequiredService<IStoreAddressLookup>()
            .FindAsync(35.5m, 51.5m, TestContext.Current.CancellationToken);

        Assert.Equal(success, result.IsSuccess);
        if (success)
        {
            Assert.Equal("Test address", result.Value);
        }
        else
        {
            Assert.Equal("Stores.AddressLookupUnavailable", result.Error.Code);
        }
    }

    private sealed class MockProvider(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(new Uri("https://neshan.example.test/reverse?lat=35.5&lng=51.5"), request.RequestUri);
            Assert.Equal("test-reverse-key", Assert.Single(request.Headers.GetValues("Api-Key")));
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent("{\"formatted_address\":\"Test address\"}")
            });
        }
    }
}
