using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Ordering;
using OrderPro.Modules.Assistant.UnitTests.Fakes;

namespace OrderPro.Modules.Assistant.UnitTests.Tools;

public sealed class AssistantOrderingQueriesTests
{
    [Fact]
    public void TryFindCartItem_matches_product_line()
    {
        var cartId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var itemId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var productId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        string json = $$"""[{"id":"{{cartId}}","items":[{"id":"{{itemId}}","productId":"{{productId}}"}]}]""";

        Assert.True(AssistantOrderingQueries.TryFindCartItem(json, productId, out Guid foundCart, out Guid foundItem));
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

        Assert.True(AssistantOrderingQueries.TryFindCartItem(json, vendorProductId, out Guid foundCart, out Guid foundItem));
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

        Assert.True(AssistantOrderingQueries.TryFindCartItem(json, productId, out Guid foundCart, out Guid foundItem));
        Assert.Equal(cartId, foundCart);
        Assert.Equal(itemId, foundItem);
    }

    [Fact]
    public void NormalizeAddJson_marks_skipped_only_as_failure()
    {
        string json = AssistantOrderingQueries.NormalizeAddJson(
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
        Result<string> json = AssistantOrderingQueries.NormalizeCartJson(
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
        Result<string> json = AssistantOrderingQueries.NormalizeCartJson("[]", customerId);

        Assert.True(json.IsSuccess);
        Assert.Contains("\"vendorBranches\":[]", json.Value, StringComparison.Ordinal);
        Assert.Contains(customerId.ToString(), json.Value, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"items\":[]", json.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void NormalizeCartJson_rejects_empty_object_as_invalid_payload()
    {
        Result<string> json = AssistantOrderingQueries.NormalizeCartJson(
            "{}",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));

        Assert.True(json.IsFailure);
        Assert.Equal("Assistant.CartPayloadInvalid", json.Error.Code);
    }

    [Fact]
    public void NormalizeCartJson_rejects_non_array_vendor_branches()
    {
        Result<string> json = AssistantOrderingQueries.NormalizeCartJson(
            """{"customerId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","vendorBranches":{}}""",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));

        Assert.True(json.IsFailure);
    }

    [Fact]
    public void NormalizeCartJson_rejects_branch_missing_items()
    {
        Result<string> json = AssistantOrderingQueries.NormalizeCartJson(
            """{"customerId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","vendorBranches":[{}]}""",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));

        Assert.True(json.IsFailure);
        Assert.Equal("Assistant.CartPayloadIncomplete", json.Error.Code);
    }

    [Fact]
    public void NormalizeCartJson_accepts_branch_with_empty_items()
    {
        Result<string> json = AssistantOrderingQueries.NormalizeCartJson(
            """{"customerId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","vendorBranches":[{"vendorBranchId":"dddddddd-dddd-dddd-dddd-dddddddddddd","items":[]}]}""",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));

        Assert.True(json.IsSuccess);
    }

    [Fact]
    public void NormalizeCartJson_rejects_mixed_valid_and_missing_product_id()
    {
        var customerId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var productId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        string payload =
            "{\"customerId\":\"" + customerId + "\",\"vendorBranches\":[{"
            + "\"vendorBranchId\":\"dddddddd-dddd-dddd-dddd-dddddddddddd\",\"items\":["
            + "{\"id\":\"eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee\",\"product\":{\"id\":\"" + productId + "\"}},"
            + "{\"id\":\"ffffffff-ffff-ffff-ffff-ffffffffffff\",\"product\":{}}"
            + "]}]}";
        Result<string> json = AssistantOrderingQueries.NormalizeCartJson(payload, customerId);

        Assert.True(json.IsFailure);
        Assert.Equal("Assistant.CartPayloadIncomplete", json.Error.Code);
    }

    [Fact]
    public async Task GetCartAsync_rejects_incomplete_success_body()
    {
        var ordering = new FakeOrderingCartApi("{}");
        Result<string> result = await AssistantOrderingQueries.GetCartAsync(
            ordering,
            "token",
            Guid.NewGuid(),
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Assistant.CartPayloadInvalid", result.Error.Code);
    }

    [Fact]
    public async Task GetCartAsync_empty_list_becomes_valid_empty_cart()
    {
        var ordering = new FakeOrderingCartApi("[]");
        var customerId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        Result<string> result = await AssistantOrderingQueries.GetCartAsync(
            ordering,
            "token",
            Guid.NewGuid(),
            customerId,
            Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Contains("\"vendorBranches\":[]", result.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AddProductsAsync_turns_failure_into_a_cart_failure()
    {
        var ordering = new FakeOrderingCartApi(
            """{"items":[]}""",
            Result.Failure<string>(Error.Problem("title", """{"title":"Internal Server Error","status":500}""")));

        Result<string> result = await AssistantOrderingQueries.AddProductsAsync(
            ordering,
            "token",
            Guid.NewGuid(),
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            [(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), 1)],
            "key-1",
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        using var body = JsonDocument.Parse(result.Value);
        Assert.False(body.RootElement.GetProperty("success").GetBoolean());
        Assert.Contains("خطای داخلی", body.RootElement.GetProperty("message").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RemoveFromCartAsync_deletes_item_when_found()
    {
        var cartId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var itemId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var productId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var ordering = new FakeOrderingCartApi(
            $$"""[{"id":"{{cartId}}","items":[{"id":"{{itemId}}","productId":"{{productId}}"}]}]""");

        Result<string> result = await AssistantOrderingQueries.RemoveFromCartAsync(
            ordering,
            "token",
            Guid.NewGuid(),
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            productId,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
    }
}
