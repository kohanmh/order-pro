using System.Net;
using System.Text;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Infrastructure.Http;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class EngagementDiscountClientPagingTests
{
    [Fact]
    public async Task GetProductCandidatesAsync_pages_through_all_pages_and_dedupes()
    {
        Guid[] allIds = Enumerable.Range(1, 25).Select(_ => Guid.NewGuid()).ToArray();
        var comboId = Guid.NewGuid();
        using var handler = new PagingHandler(allIds, comboId);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var client = new EngagementDiscountClient(http);

        Result<DiscountProductCandidates> result = await client.GetProductCandidatesAsync(
            Guid.NewGuid(),
            [],
            [],
            "token",
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(allIds, result.Value.ProductIds);
        Assert.Equal(3, handler.RequestedPages.Count);
        Assert.Equal([1, 2, 3], handler.RequestedPages);
        Assert.All(handler.RequestedPageSizes, size => Assert.Equal(10, size));
        DiscountComboCandidate combo = Assert.Single(result.Value.ComboCandidates);
        Assert.Equal(comboId, combo.DiscountId);
        Assert.Equal(2, combo.Products.Count);
    }

    private sealed class PagingHandler(Guid[] allIds, Guid comboId) : HttpMessageHandler
    {
        public List<int> RequestedPages { get; } = [];

        public List<int> RequestedPageSizes { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string payload = request.Content is null
                ? "{}"
                : await request.Content.ReadAsStringAsync(cancellationToken);
            using var document = JsonDocument.Parse(payload);
            int page = document.RootElement.GetProperty("page").GetInt32();
            int pageSize = document.RootElement.GetProperty("pageSize").GetInt32();
            RequestedPages.Add(page);
            RequestedPageSizes.Add(pageSize);

            Guid[] pageIds = allIds.Skip((page - 1) * pageSize).Take(pageSize).ToArray();
            var body = new
            {
                productIds = pageIds,
                comboCandidates = new[]
                {
                    new
                    {
                        discountId = comboId,
                        name = "combo",
                        products = new[]
                        {
                            new { productId = allIds[0], quantity = 1 },
                            new { productId = allIds[1], quantity = 2 }
                        }
                    }
                },
                page,
                pageSize,
                totalCount = allIds.Length,
                hasNextPage = page * pageSize < allIds.Length
            };

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(body),
                    Encoding.UTF8,
                    "application/json")
            };
        }
    }
}
