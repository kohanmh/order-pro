using System.Net;
using System.Text;
using OrderPro.Modules.SalesAi.Application.Abstractions.Ordering;
using OrderPro.Modules.SalesAi.Infrastructure.Http;

namespace OrderPro.Modules.SalesAi.UnitTests;

public sealed class SalesCartClientResilienceTests
{
    [Fact]
    public async Task AddProductsAsync_sends_customer_store_lines_and_idempotency_key()
    {
        using var handler = new CapturingHandler(HttpStatusCode.OK);
        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://ordering.test/")
        };
        var sut = new SalesCartClient(client);
        var customerId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        Assert.True(await sut.AddProductsAsync(
            customerId,
            storeId,
            [new SalesCartLine(productId, 2)],
            "offer-apply-1",
            TestContext.Current.CancellationToken));
        Assert.Equal("/v1/ordering/carts/add-products", handler.Path);
        Assert.Contains($"\"customerId\":\"{customerId}\"", handler.Body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"\"storeId\":\"{storeId}\"", handler.Body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"\"productId\":\"{productId}\"", handler.Body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"idempotencyKey\":\"offer-apply-1\"", handler.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AddProductsAsync_returns_false_for_provider_failure_and_timeout()
    {
        using var failedHandler = new CapturingHandler(HttpStatusCode.BadGateway);
        using var failedClient = new HttpClient(failedHandler)
        {
            BaseAddress = new Uri("http://ordering.test/")
        };
        var sut = new SalesCartClient(failedClient);
        Assert.False(await sut.AddProductsAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [new SalesCartLine(Guid.NewGuid(), 1)],
            "offer-apply-failed",
            TestContext.Current.CancellationToken));

        using var timeoutHandler = new TimeoutHandler();
        using var timeoutClient = new HttpClient(timeoutHandler)
        {
            BaseAddress = new Uri("http://ordering.test/"),
            Timeout = TimeSpan.FromMilliseconds(20)
        };
        var timeoutClientFacade = new SalesCartClient(timeoutClient);
        Assert.False(await timeoutClientFacade.AddProductsAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [new SalesCartLine(Guid.NewGuid(), 1)],
            "offer-apply-timeout",
            TestContext.Current.CancellationToken));
    }

    private sealed class CapturingHandler(HttpStatusCode statusCode) : HttpMessageHandler
    {
        public string Path { get; private set; } = string.Empty;
        public string Body { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Path = request.RequestUri?.PathAndQuery ?? string.Empty;
            Body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            string payload = statusCode == HttpStatusCode.OK
                ? """{"added":[{"productId":"00000000-0000-0000-0000-000000000001"}],"skipped":[]}"""
                : "{}";
            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
        }
    }

    private sealed class TimeoutHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }
}
