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
    public async Task GetProductCandidatesAsync_uses_one_bulk_store_scoped_request()
    {
        Guid[] allIds = Enumerable.Range(1, 25).Select(_ => Guid.NewGuid()).ToArray();
        var comboId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        using var handler = new BulkHandler(allIds, comboId);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var client = new EngagementDiscountClient(http);

        Result<DiscountProductCandidates> result = await client.GetProductCandidatesAsync(
            Guid.NewGuid(),
            [],
            [],
            "token",
            TestContext.Current.CancellationToken,
            couponCodes: null,
            storeId);

        Assert.True(result.IsSuccess);
        Assert.Equal(allIds, result.Value.ProductIds);
        Assert.Equal(1, handler.RequestCount);
        Assert.Equal(storeId, handler.LastStoreId);
        Assert.Equal(1, handler.LastPage);
        Assert.Equal(100, handler.LastPageSize);
        DiscountComboCandidate combo = Assert.Single(result.Value.ComboCandidates);
        Assert.Equal(comboId, combo.DiscountId);
        Assert.Equal(2, combo.Products.Count);
    }

    [Fact]
    public async Task Branch_candidate_request_passes_branch_before_server_paging()
    {
        var branchId = Guid.NewGuid();
        using var handler = new BulkHandler([Guid.NewGuid(), Guid.NewGuid()], Guid.NewGuid());
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var client = new EngagementDiscountClient(http);

        Result<DiscountProductCandidates> result = await client.GetProductCandidatesForBranchAsync(
            Guid.NewGuid(), [], [], "token", Guid.NewGuid(), branchId,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(branchId, handler.LastVendorBranchId);
        Assert.Equal(1, handler.RequestCount);
        Assert.Equal(100, handler.LastPageSize);
    }

    private sealed class BulkHandler(Guid[] allIds, Guid comboId) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        public Guid? LastStoreId { get; private set; }

        public int LastPage { get; private set; }

        public int LastPageSize { get; private set; }
        public Guid? LastVendorBranchId { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            string payload = request.Content is null
                ? "{}"
                : await request.Content.ReadAsStringAsync(cancellationToken);
            using var document = JsonDocument.Parse(payload);
            LastStoreId = document.RootElement.GetProperty("storeId").GetGuid();
            LastVendorBranchId = document.RootElement.GetProperty("vendorBranchId").ValueKind == JsonValueKind.Null
                ? null
                : document.RootElement.GetProperty("vendorBranchId").GetGuid();
            LastPage = document.RootElement.GetProperty("page").GetInt32();
            LastPageSize = document.RootElement.GetProperty("pageSize").GetInt32();

            var body = new
            {
                productIds = allIds.Concat([allIds[0]]).ToArray(),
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
                page = LastPage,
                pageSize = LastPageSize,
                totalCount = allIds.Length,
                hasNextPage = false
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
