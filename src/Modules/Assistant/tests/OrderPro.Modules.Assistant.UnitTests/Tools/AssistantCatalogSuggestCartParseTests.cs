using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Ordering;
using OrderPro.Modules.Assistant.Application.Tools;

namespace OrderPro.Modules.Assistant.UnitTests.Tools;

public sealed class AssistantCatalogSuggestCartParseTests
{
    private static readonly Guid OilId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid PowderId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public void ParseCartProductIds_reads_nested_product_id_in_vendor_branches()
    {
        var payload = Result.Success(
            $$"""
            {
              "id":"dddddddd-dddd-dddd-dddd-dddddddddddd",
              "customerId":"11111111-1111-1111-1111-111111111111",
              "vendorBranches":[
                {
                  "vendorBranchId":"eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee",
                  "items":[{"id":"ffffffff-ffff-ffff-ffff-ffffffffffff","product":{"id":"{{OilId}}"},"quantity":8}]
                }
              ]
            }
            """);

        AssistantCatalogSuggest.CartProductParseResult parsed = AssistantCatalogSuggest.ParseCartProductIds(payload);

        Assert.True(parsed.Trusted);
        Assert.Equal(AssistantCartStatus.Valid, parsed.Status);
        Assert.Contains(OilId, parsed.ProductIds);
        Assert.DoesNotContain(PowderId, parsed.ProductIds);
    }

    [Fact]
    public void ParseCartProductIds_failed_cart_is_untrusted()
    {
        AssistantCatalogSuggest.CartProductParseResult parsed =
            AssistantCatalogSuggest.ParseCartProductIds(Result.Failure<string>(Error.Problem("Ordering.Down", "down")));

        Assert.False(parsed.Trusted);
        Assert.Equal(AssistantCartStatus.Unavailable, parsed.Status);
        Assert.Empty(parsed.ProductIds);
    }

    [Fact]
    public void ParseCartProductIds_incomplete_branch_is_untrusted()
    {
        var payload = Result.Success(
            """{"vendorBranches":[{"vendorBranchId":"eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee"}]}""");

        AssistantCatalogSuggest.CartProductParseResult parsed = AssistantCatalogSuggest.ParseCartProductIds(payload);

        Assert.False(parsed.Trusted);
        Assert.Equal(AssistantCartStatus.Incomplete, parsed.Status);
    }

    [Fact]
    public void ParseCartProductIds_valid_empty_branched_cart_is_trusted()
    {
        var payload = Result.Success(
            """{"customerId":"11111111-1111-1111-1111-111111111111","vendorBranches":[]}""");

        AssistantCatalogSuggest.CartProductParseResult parsed = AssistantCatalogSuggest.ParseCartProductIds(payload);

        Assert.True(parsed.Trusted);
        Assert.Equal(AssistantCartStatus.ValidEmpty, parsed.Status);
        Assert.Empty(parsed.ProductIds);
    }

    [Fact]
    public void ParseCartProductIds_mixed_valid_and_invalid_product_is_incomplete_not_trusted()
    {
        var payload = Result.Success(
            $$"""
            {
              "customerId":"11111111-1111-1111-1111-111111111111",
              "vendorBranches":[
                {
                  "vendorBranchId":"eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee",
                  "items":[
                    {"id":"ffffffff-ffff-ffff-ffff-ffffffffffff","product":{"id":"{{OilId}}"},"quantity":1},
                    {"id":"99999999-9999-9999-9999-999999999999","product":{},"quantity":2}
                  ]
                }
              ]
            }
            """);

        AssistantCatalogSuggest.CartProductParseResult parsed = AssistantCatalogSuggest.ParseCartProductIds(payload);

        Assert.False(parsed.Trusted);
        Assert.Equal(AssistantCartStatus.Incomplete, parsed.Status);
        Assert.Empty(parsed.ProductIds);
    }
}
