using System.Net;
using System.Text;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Domain;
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

    private sealed class StubHandler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            HttpResponseMessage response = new(HttpStatusCode.BadRequest)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            return Task.FromResult(response);
        }
    }
}
