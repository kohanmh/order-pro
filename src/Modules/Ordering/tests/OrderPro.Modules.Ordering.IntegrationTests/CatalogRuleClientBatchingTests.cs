using System.Net;
using System.Text;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Infrastructure.Http;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class CatalogRuleClientBatchingTests
{
    [Fact]
    public async Task GetMany_splits_unique_product_ids_into_batches_of_100()
    {
        Guid[] productIds = Enumerable.Range(0, 205)
            .Select(_ => Guid.NewGuid())
            .ToArray();
        using var handler = new FactsHandler();
        using var http = new HttpClient(handler, disposeHandler: false)
        {
            BaseAddress = new Uri("https://catalog.test/")
        };
        var client = new CatalogRuleClient(http);

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> result =
            await client.GetManyAsync(
                [.. productIds, productIds[0], productIds[1]],
                Guid.NewGuid(),
                Guid.NewGuid(),
                "token",
                TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(205, result.Value.Count);
        Assert.Equal([100, 100, 5], handler.BatchSizes);
    }

    [Fact]
    public async Task GetMany_returns_failure_when_any_batch_fails()
    {
        Guid[] productIds = Enumerable.Range(0, 101)
            .Select(_ => Guid.NewGuid())
            .ToArray();
        using var handler = new FactsHandler { FailBatch = 2 };
        using var http = new HttpClient(handler, disposeHandler: false)
        {
            BaseAddress = new Uri("https://catalog.test/")
        };
        var client = new CatalogRuleClient(http);

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> result =
            await client.GetManyAsync(
                productIds,
                Guid.NewGuid(),
                Guid.NewGuid(),
                "token",
                TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(2, handler.RequestCount);
    }

    private sealed class FactsHandler : HttpMessageHandler
    {
        public List<int> BatchSizes { get; } = [];
        public int RequestCount { get; private set; }
        public int? FailBatch { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/v1/catalog/products/discount-facts", request.RequestUri?.AbsolutePath);
            HttpContent content = Assert.IsAssignableFrom<HttpContent>(request.Content);
            using var body = JsonDocument.Parse(
                await content.ReadAsStringAsync(cancellationToken));
            Guid[] ids = body.RootElement.GetProperty("productIds")
                .EnumerateArray()
                .Select(item => item.GetGuid())
                .ToArray();
            BatchSizes.Add(ids.Length);
            if (FailBatch == RequestCount)
            {
                return new HttpResponseMessage(HttpStatusCode.BadGateway);
            }

            string json = JsonSerializer.Serialize(
                ids.Select(id => new
                {
                    productId = id,
                    productName = "Product",
                    productSku = "SKU",
                    unit = "piece",
                    minOrderQuantity = 1,
                    maxOrderQuantity = 1000,
                    packSize = 1,
                    piecesPerCarton = 1,
                    taxPercent = 0m,
                    categoryIds = Array.Empty<Guid>(),
                    allowedPaymentMethodIds = (Guid[]?)null,
                    allowedDeliveryMethodIds = (Guid[]?)null
                }));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        }
    }
}
