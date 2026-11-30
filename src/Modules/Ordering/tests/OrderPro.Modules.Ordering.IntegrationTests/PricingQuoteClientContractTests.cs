using OrderPro.Modules.Ordering.Domain;
using System.Net;
using System.Text;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Infrastructure.Http;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class PricingQuoteClientContractTests
{
    [Fact]
    public async Task PricingFailureReadsCodeFromStandardApiEnvelopeData()
    {
        const string body = """
            {"isSuccess":false,"message":"Ownership projection rejected the scope.","data":{"code":"invalid_pricing_scope","traceId":"trace","errors":null}}
            """;
        using var handler = new StubHandler(body);
        using var http = new HttpClient(handler, disposeHandler: false)
        {
            BaseAddress = new Uri("https://pricing.test/")
        };
        var client = new PricingQuoteClient(http);

        Result<VerifiedQuote> result = await client.ResolveAsync(
            Guid.NewGuid(),
            1,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "token",
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(OrderingErrors.PricingQuoteFailed.Code, result.Error.Code);
    }

    [Fact]
    public async Task Batch_quote_rejects_an_incomplete_response_after_one_request()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        string body = JsonSerializer.Serialize(new
        {
            items = new[]
            {
                new
                {
                    quantity = 2,
                    quote = new
                    {
                        vendorProductId = first,
                        productId = Guid.NewGuid(),
                        vendorId = Guid.NewGuid(),
                        vendorBranchId = Guid.NewGuid(),
                        sellPrice = 100,
                        unitCost = 0,
                        currency = "IRR",
                        pricingSource = "vendor_price",
                        pricingReference = "test",
                        vendorName = "Test",
                        pricedAtUtc = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc),
                        validFromUtc = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc)
                    }
                }
            }
        });
        using var handler = new StubHandler(body, HttpStatusCode.OK);
        using var http = new HttpClient(handler, disposeHandler: false)
        {
            BaseAddress = new Uri("https://pricing.test/")
        };
        var client = new PricingQuoteClient(http);

        Result<IReadOnlyList<VerifiedQuote>> result = await client.ResolveManyAsync(
            Guid.NewGuid(), Guid.NewGuid(),
            [new VerifiedQuoteRequest(first, 2), new VerifiedQuoteRequest(second, 3)],
            "token", TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(OrderingErrors.PricingQuoteFailed.Code, result.Error.Code);
        Assert.Equal(1, handler.RequestCount);
        Assert.Equal("/v1/pricing/verified-offer-quotes", handler.LastPath);
    }

    private sealed class StubHandler(string body, HttpStatusCode status = HttpStatusCode.BadRequest) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }
        public string? LastPath { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            LastPath = request.RequestUri?.AbsolutePath;
            HttpResponseMessage response = new(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            return Task.FromResult(response);
        }
    }
}
