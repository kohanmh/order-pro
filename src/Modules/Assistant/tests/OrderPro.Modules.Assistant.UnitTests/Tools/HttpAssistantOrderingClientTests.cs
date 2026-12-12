using System.Net;
using System.Text;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Ordering;

namespace OrderPro.Modules.Assistant.UnitTests.Tools;

public sealed class HttpAssistantOrderingClientTests
{
    [Fact]
    public async Task AddProductsAsync_posts_add_products_with_catalog_product_id()
    {
        using var inner = new CaptureHandler("""{"cartId":"dddddddd-dddd-dddd-dddd-dddddddddddd","added":[]}""");
        using var client = new HttpClient(inner, disposeHandler: false)
        {
            BaseAddress = new Uri("http://localhost/")
        };
        var sut = new HttpAssistantOrderingClient(client);
        var productId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var customerId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var storeId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

        Result<string> result = await sut.AddProductsAsync(
            "token",
            customerId,
            storeId,
            [(productId, 2)],
            "key-1",
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Post, inner.Method);
        Assert.Equal("/v1/ordering/carts/add-products", inner.Path);
        Assert.Contains($"\"productId\":\"{productId}\"", inner.Body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"quantity\":2", inner.Body, StringComparison.Ordinal);
        Assert.Contains($"\"customerId\":\"{customerId}\"", inner.Body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"\"storeId\":\"{storeId}\"", inner.Body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetCartAsync_uses_store_scoped_cart_list()
    {
        var cartId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        using var inner = new CaptureHandler($$"""[{"id":"{{cartId}}","items":[]}]""");
        using var client = new HttpClient(inner, disposeHandler: false)
        {
            BaseAddress = new Uri("http://localhost/")
        };
        var sut = new HttpAssistantOrderingClient(client);
        var storeId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

        Result<string> result = await sut.GetCartAsync(
            "token",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            storeId,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal($"/v1/ordering/carts?storeId={storeId}", inner.Path);
        Assert.Contains($"\"id\":\"{cartId}\"", result.Value, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith("{", result.Value);
    }

    [Fact]
    public async Task GetRecentOrdersAsync_uses_public_orders_route_with_customer_and_store_scope()
    {
        using var inner = new CaptureHandler("[]");
        using var client = new HttpClient(inner, disposeHandler: false)
        {
            BaseAddress = new Uri("http://localhost/")
        };
        var sut = new HttpAssistantOrderingClient(client);
        var customerId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var storeId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

        Result<string> result = await sut.GetRecentOrdersAsync(
            "token",
            customerId,
            storeId,
            5,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            $"/v1/orders?customerId={customerId}&storeId={storeId}&pageSize=5",
            inner.Path);
    }

    [Fact]
    public void TryFindCartItem_matches_product_line()
    {
        var cartId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var itemId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var productId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        string json = $$"""[{"id":"{{cartId}}","items":[{"id":"{{itemId}}","productId":"{{productId}}"}]}]""";

        Assert.True(HttpAssistantOrderingClient.TryFindCartItem(json, productId, out Guid foundCart, out Guid foundItem));
        Assert.Equal(cartId, foundCart);
        Assert.Equal(itemId, foundItem);
    }

    [Fact]
    public void TryFindCartItem_matches_vendor_product_id()
    {
        var cartId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var itemId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var vendorProductId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        string json = $$"""[{"id":"{{cartId}}","items":[{"id":"{{itemId}}","productId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","vendorProductId":"{{vendorProductId}}"}]}]""";

        Assert.True(HttpAssistantOrderingClient.TryFindCartItem(json, vendorProductId, out Guid foundCart, out Guid foundItem));
        Assert.Equal(cartId, foundCart);
        Assert.Equal(itemId, foundItem);
    }

    [Fact]
    public void TryFindCartItem_matches_vendor_branch_nested_product()
    {
        var cartId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var itemId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var productId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        string json =
            "{\"id\":\"" + cartId + "\",\"vendorBranches\":[{\"vendorBranchId\":\"cccccccc-cccc-cccc-cccc-cccccccccccc\",\"items\":[{\"id\":\""
            + itemId + "\",\"product\":{\"id\":\"" + productId + "\",\"name\":\"روغن\"}}]}]}";

        Assert.True(HttpAssistantOrderingClient.TryFindCartItem(json, productId, out Guid foundCart, out Guid foundItem));
        Assert.Equal(cartId, foundCart);
        Assert.Equal(itemId, foundItem);
    }

    [Fact]
    public void NormalizeAddJson_marks_skipped_only_as_failure()
    {
        string json = HttpAssistantOrderingClient.NormalizeAddJson(
            """{"cartId":"dddddddd-dddd-dddd-dddd-dddddddddddd","added":[],"skipped":[{"productId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","reason":"offer_unavailable"}]}""");

        using var skipped = JsonDocument.Parse(json);
        Assert.False(skipped.RootElement.GetProperty("success").GetBoolean());
        Assert.Contains("offer_unavailable", skipped.RootElement.GetProperty("message").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public void NormalizeCartJson_keeps_the_customer_cart_not_a_newer_empty_cart()
    {
        var customerId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var filled = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        Result<string> json = HttpAssistantOrderingClient.NormalizeCartJson(
            $$"""
            [
              {"id":"11111111-1111-1111-1111-111111111111","customerId":"cccccccc-cccc-cccc-cccc-cccccccccccc","subtotalMinorUnits":0,"totalMinorUnits":0,"vendorBranches":[]},
              {"id":"{{filled}}","customerId":"{{customerId}}","subtotalMinorUnits":1170000,"totalMinorUnits":1170000,"vendorBranches":[{"items":[]}]}
            ]
            """,
            customerId);

        Assert.True(json.IsSuccess);
        Assert.Contains(filled.ToString(), json.Value, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("11111111-1111-1111-1111-111111111111", json.Value, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NormalizeCartJson_empty_array_is_valid_empty_branched_cart()
    {
        var customerId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        Result<string> json = HttpAssistantOrderingClient.NormalizeCartJson("[]", customerId);

        Assert.True(json.IsSuccess);
        Assert.Contains("\"vendorBranches\":[]", json.Value, StringComparison.Ordinal);
        Assert.Contains(customerId.ToString(), json.Value, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"items\":[]", json.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void NormalizeCartJson_rejects_empty_object_as_invalid_payload()
    {
        Result<string> json = HttpAssistantOrderingClient.NormalizeCartJson(
            "{}",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));

        Assert.True(json.IsFailure);
        Assert.Equal("Assistant.CartPayloadInvalid", json.Error.Code);
    }

    [Fact]
    public void NormalizeCartJson_rejects_non_array_vendor_branches()
    {
        Result<string> json = HttpAssistantOrderingClient.NormalizeCartJson(
            """{"customerId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","vendorBranches":{}}""",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));

        Assert.True(json.IsFailure);
    }

    [Fact]
    public void NormalizeCartJson_rejects_branch_missing_items()
    {
        Result<string> json = HttpAssistantOrderingClient.NormalizeCartJson(
            """{"customerId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","vendorBranches":[{}]}""",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));

        Assert.True(json.IsFailure);
        Assert.Equal("Assistant.CartPayloadInvalid", json.Error.Code);
    }

    [Fact]
    public void NormalizeCartJson_accepts_branch_with_empty_items()
    {
        Result<string> json = HttpAssistantOrderingClient.NormalizeCartJson(
            """{"customerId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","vendorBranches":[{"vendorBranchId":"dddddddd-dddd-dddd-dddd-dddddddddddd","items":[]}]}""",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));

        Assert.True(json.IsSuccess);
    }

    [Fact]
    public async Task GetCartAsync_rejects_incomplete_success_body()
    {
        using var inner = new CaptureHandler("{}");
        using var client = new HttpClient(inner, disposeHandler: false)
        {
            BaseAddress = new Uri("http://localhost/")
        };
        var sut = new HttpAssistantOrderingClient(client);

        Result<string> result = await sut.GetCartAsync(
            "token",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Assistant.CartPayloadInvalid", result.Error.Code);
    }

    [Fact]
    public async Task GetCartAsync_empty_list_becomes_valid_empty_cart()
    {
        using var inner = new CaptureHandler("[]");
        using var client = new HttpClient(inner, disposeHandler: false)
        {
            BaseAddress = new Uri("http://localhost/")
        };
        var sut = new HttpAssistantOrderingClient(client);
        var customerId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        Result<string> result = await sut.GetCartAsync(
            "token",
            customerId,
            Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Contains("\"vendorBranches\":[]", result.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AddProductsAsync_turns_internal_error_into_a_cart_failure()
    {
        using var inner = new CaptureHandler("""{"title":"Internal Server Error","status":500}""", HttpStatusCode.InternalServerError);
        using var client = new HttpClient(inner, disposeHandler: false)
        {
            BaseAddress = new Uri("http://localhost/")
        };
        var sut = new HttpAssistantOrderingClient(client);

        Result<string> result = await sut.AddProductsAsync(
            "token",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            [(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), 1)],
            "key-1",
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        using var body = JsonDocument.Parse(result.Value);
        Assert.False(body.RootElement.GetProperty("success").GetBoolean());
        Assert.Contains("خطای داخلی", body.RootElement.GetProperty("message").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Internal Server Error", body.RootElement.GetProperty("message").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RemoveFromCartAsync_deletes_item_with_idempotency_key()
    {
        var cartId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var itemId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var productId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        using var inner = new CaptureHandler(
            $$"""[{"id":"{{cartId}}","items":[{"id":"{{itemId}}","productId":"{{productId}}"}]}]""");
        using var client = new HttpClient(inner, disposeHandler: false)
        {
            BaseAddress = new Uri("http://localhost/")
        };
        var sut = new HttpAssistantOrderingClient(client);

        Result<string> result = await sut.RemoveFromCartAsync(
            "token",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            productId,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Delete, inner.Method);
        Assert.Contains($"/v1/ordering/carts/{cartId}/items/{itemId}?key=", inner.Path, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class CaptureHandler(string payload, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }

        public string? Path { get; private set; }

        public string Body { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Method = request.Method;
            Path = request.RequestUri?.PathAndQuery;
            if (request.Content is not null)
            {
                Body = await request.Content.ReadAsStringAsync(cancellationToken);
            }

            return new HttpResponseMessage(status)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
        }
    }
}
