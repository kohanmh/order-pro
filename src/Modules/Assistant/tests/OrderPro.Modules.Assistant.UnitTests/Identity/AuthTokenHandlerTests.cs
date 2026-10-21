using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;
using OrderPro.Modules.Assistant.Infrastructure.Identity;

namespace OrderPro.Modules.Assistant.UnitTests.Identity;

public sealed class AuthTokenHandlerTests
{
    [Fact]
    public async Task SendAsync_copies_bearer_from_http_context()
    {
        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext()
        };
        accessor.HttpContext.Request.Headers.Authorization = "Bearer mobile-jwt";
        var inner = new CaptureHandler();
        using var sut = new AuthTokenHandler(accessor) { InnerHandler = inner };
        using var client = new HttpClient(sut, disposeHandler: false)
        {
            BaseAddress = new Uri("http://localhost/")
        };
        using var content = new StringContent("{}");

        using HttpResponseMessage response = await client.PostAsync(
            "v1/identity/runtime-settings/values",
            content,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Bearer", inner.Authorization?.Scheme);
        Assert.Equal("mobile-jwt", inner.Authorization?.Parameter);
    }

    [Fact]
    public async Task SendAsync_leaves_authorization_empty_without_http_context()
    {
        var inner = new CaptureHandler();
        var accessor = new HttpContextAccessor();
        using var sut = new AuthTokenHandler(accessor) { InnerHandler = inner };
        using var client = new HttpClient(sut, disposeHandler: false)
        {
            BaseAddress = new Uri("http://localhost/")
        };
        using var content = new StringContent("{}");

        using HttpResponseMessage response = await client.PostAsync(
            "v1/identity/runtime-settings/values",
            content,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(inner.Authorization);
    }

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public AuthenticationHeaderValue? Authorization { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Authorization = request.Headers.Authorization;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
