using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Infrastructure.Identity.Finnotech;

namespace OrderPro.Modules.Identity.IntegrationTests;

public sealed class FinnotechTokenServiceTests
{
    [Fact]
    public async Task Caches_issued_token_and_refreshes_when_access_expired()
    {
        using var handler = new SequenceHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.finnotech.ir/") };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        IOptions<FinnotechOptions> options = Options.Create(new FinnotechOptions
        {
            BaseUrl = "https://api.finnotech.ir/",
            TokenPath = "dev/v2/oauth2/token",
            ClientId = "app",
            ClientSecret = "secret",
            Nid = "0123456789",
            Scopes = "facility:shahkar:get",
            RefreshSkewSeconds = 0
        });
        var service = new FinnotechTokenService(http, options, cache);

        Result<string> first = await service.GetAccessTokenAsync(TestContext.Current.CancellationToken);
        Assert.True(first.IsSuccess);
        Assert.Equal("access-1", first.Value);
        Assert.Equal(1, handler.IssueCount);

        Result<string> cached = await service.GetAccessTokenAsync(TestContext.Current.CancellationToken);
        Assert.True(cached.IsSuccess);
        Assert.Equal("access-1", cached.Value);
        Assert.Equal(1, handler.IssueCount);

        cache.Set(
            FinnotechTokenService.CacheKey,
            new FinnotechTokenService.CachedToken("stale", "refresh-1", DateTime.UtcNow.AddMinutes(-1)),
            TimeSpan.FromMinutes(5));

        Result<string> refreshed = await service.GetAccessTokenAsync(TestContext.Current.CancellationToken);
        Assert.True(refreshed.IsSuccess);
        Assert.Equal("access-refreshed", refreshed.Value);
        Assert.Equal(1, handler.RefreshCount);
        Assert.Equal(1, handler.IssueCount);
    }

    private sealed class SequenceHandler : HttpMessageHandler
    {
        public int IssueCount { get; private set; }
        public int RefreshCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/dev/v2/oauth2/token", request.RequestUri?.AbsolutePath);
            Assert.Equal("Basic", request.Headers.Authorization?.Scheme);
            string expected = Convert.ToBase64String(Encoding.UTF8.GetBytes("app:secret"));
            Assert.Equal(expected, request.Headers.Authorization?.Parameter);
            Assert.NotNull(request.Content);

            using var body = JsonDocument.Parse(await request.Content.ReadAsStringAsync(cancellationToken));
            string grant = body.RootElement.GetProperty("grant_type").GetString()!;
            if (grant == "client_credentials")
            {
                IssueCount++;
                return Json(new
                {
                    status = "DONE",
                    result = new
                    {
                        value = "access-1",
                        lifeTime = 300000,
                        refreshToken = "refresh-1"
                    }
                });
            }

            Assert.Equal("refresh_token", grant);
            Assert.Equal("CLIENT-CREDENTIAL", body.RootElement.GetProperty("token_type").GetString());
            Assert.Equal("refresh-1", body.RootElement.GetProperty("refresh_token").GetString());
            RefreshCount++;
            return Json(new
            {
                status = "DONE",
                result = new
                {
                    value = "access-refreshed",
                    lifeTime = 300000,
                    refreshToken = "refresh-2"
                }
            });
        }

        private static HttpResponseMessage Json(object payload) =>
            new(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(payload)
            };
    }
}
