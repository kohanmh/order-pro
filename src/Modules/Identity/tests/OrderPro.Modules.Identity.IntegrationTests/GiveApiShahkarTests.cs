using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Application.Settings;
using OrderPro.Modules.Identity.Bootstrapper;
using OrderPro.Modules.Identity.Infrastructure.Identity;

namespace OrderPro.Modules.Identity.IntegrationTests;

public sealed class GiveApiShahkarTests
{
    [Theory]
    [InlineData(true, true, false, null)]
    [InlineData(false, true, false, null)]
    [InlineData(null, false, false, "Shahkar.InvalidResponse")]
    [InlineData(null, false, true, "Shahkar.Timeout")]
    public async Task Verifies_using_the_gateway_contract(
        bool? matched,
        bool expectedSuccess,
        bool timeout,
        string? expectedErrorCode)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=fixture;User ID=fixture_read;Password=unused",
                ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=fixture;User ID=fixture_write;Password=unused",
                ["Shahkar:Customer"] = "test-customer",
                ["Shahkar:CustomerKey"] = "test-key",
                ["Shahkar:TokenUrl"] = "https://example.test/token",
                ["Shahkar:VerifyUrl"] = "https://example.test/send",
                ["Shahkar:InstanceId"] = "1489",
                ["Shahkar:Action"] = "send@354",
                ["Finnotech:BaseUrl"] = "https://api.finnotech.ir/",
                ["Finnotech:ClientId"] = "unused",
                ["Finnotech:ClientSecret"] = "unused",
                ["Finnotech:Nid"] = "0123456789"
            }).Build();

        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        services.AddIdentityModule(configuration);
        services.AddSingleton<IRuntimeSettingReader, GolrangOnlySettings>();
        services.AddHttpClient<GolrangShahkarClient>()
            .ConfigurePrimaryHttpMessageHandler(() => new GiveApiHandler(matched, timeout));

        await using ServiceProvider provider = services.BuildServiceProvider();
        IShahkarVerifier verifier = provider.GetRequiredService<IShahkarVerifier>();
        Result<bool> result = await verifier.VerifyAsync("09120000000", "0000000000", TestContext.Current.CancellationToken);

        Assert.Equal(expectedSuccess, result.IsSuccess);
        if (result.IsSuccess)
        {
            Assert.Equal(matched, result.Value);
        }
        else
        {
            Assert.Equal(expectedErrorCode, result.Error.Code);
        }
    }

    private sealed class GolrangOnlySettings : IRuntimeSettingReader
    {
        public Task<IReadOnlyList<RuntimeSettingSnapshot>> DescribeAllAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<RuntimeSettingSnapshot>>([]);

        public Task<T> GetAsync<T>(string key, T fallback, CancellationToken cancellationToken = default) =>
            Task.FromResult(
                key == InquiryProviderKeys.ShahkarProvider && typeof(T) == typeof(string)
                    ? (T)(object)InquiryProviderKeys.Golrang
                    : fallback);

        public Task InvalidateAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class GiveApiHandler(bool? matched, bool timeout) : HttpMessageHandler
    {
        private bool _tokenRequested;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.NotNull(request.Content);

            if (!_tokenRequested)
            {
                Assert.Equal("/token", request.RequestUri?.AbsolutePath);
                Assert.Equal("test-customer", Assert.Single(request.Headers.GetValues("cust")));
                Assert.Equal("test-key", Assert.Single(request.Headers.GetValues("key")));
                Assert.Empty(await request.Content.ReadAsStringAsync(cancellationToken));
                _tokenRequested = true;
                return Json("""{"status":"success","token":"test-token"}""");
            }

            Assert.Equal("/send", request.RequestUri?.AbsolutePath);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("test-token", request.Headers.Authorization?.Parameter);
            Assert.Equal("1489", Assert.Single(request.Headers.GetValues("instanceid")));
            Assert.Equal("send@354", Assert.Single(request.Headers.GetValues("action")));
            Assert.True(request.Content.Headers.ContentLength > 0);
            Assert.Equal("application/json", request.Content.Headers.ContentType?.MediaType);
            using var body = JsonDocument.Parse(await request.Content.ReadAsStringAsync(cancellationToken));
            Assert.Equal("09120000000", body.RootElement.GetProperty("mobileNumber").GetString());
            Assert.Equal("0000000000", body.RootElement.GetProperty("nationalCode").GetString());
            if (timeout)
            {
                throw new TaskCanceledException("Mock provider timeout");
            }

            return Json(JsonSerializer.Serialize(new
            {
                response = new
                {
                    service = new { data = new { isSuccess = true, data = new { result = new { isMatched = matched } } } }
                }
            }));
        }

        private static HttpResponseMessage Json(string content) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(content, Encoding.UTF8, "application/json")
        };
    }
}
