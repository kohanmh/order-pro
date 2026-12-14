using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Application.Pricing;
using OrderPro.Modules.Assistant.UnitTests.Fakes;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class AssistantStagePolishTests
{
    [Fact]
    public void Explicit_weight_and_brand_score_above_popularity_threshold()
    {
        double matched = AssistantAttributeMatch.Score(
            "روغن مایع ۹۰۰ گرم تبرک",
            "تبرک",
            "روغن مایع ۹۰۰ گرم",
            "تبرک");
        double popular = AssistantAttributeMatch.Score("روغن جامد محبوب", "دیگر", "روغن مایع ۹۰۰ گرم", "تبرک");

        Assert.True(matched >= 0.9d);
        Assert.True(popular < 0.75d);
    }

    [Fact]
    public void Substitute_priority_is_pack_then_brand_then_similar_then_price_then_discount()
    {
        var pack = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var brand = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var similar = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var price = Guid.Parse("44444444-4444-4444-4444-444444444444");
        var discount = Guid.Parse("55555555-5555-5555-5555-555555555555");
        AssistantSubstituteSource source = new("روغن مایع تبرک", "تبرک", 12, 1000m);

        IReadOnlyList<(AssistantSubstituteCandidate Candidate, string Kind)> ranked = AssistantSubstituteRanker.Rank(
            source,
            [
                new AssistantSubstituteCandidate(discount, "تخفیف ویژه", "بی‌نام", 12, 400m, true),
                new AssistantSubstituteCandidate(price, "کالای هم‌قیمت", "بی‌نام", 12, 1100m, false),
                new AssistantSubstituteCandidate(similar, "روغن مایع رقیب", "رقیب", 12, 2000m, false),
                new AssistantSubstituteCandidate(brand, "سرکه تبرک", "تبرک", 12, 3000m, false),
                new AssistantSubstituteCandidate(pack, "روغن مایع تبرک", "تبرک", 6, 800m, false)
            ]);

        Assert.Equal(
            [
                AssistantSubstituteRanker.SameProductDifferentPack,
                AssistantSubstituteRanker.SameBrandCategory,
                AssistantSubstituteRanker.OtherBrandSimilar,
                AssistantSubstituteRanker.PriceBand,
                AssistantSubstituteRanker.DiscountedSubstitute
            ],
            ranked.Select(item => item.Kind).ToArray());
        Assert.Equal(pack, ranked[0].Candidate.ProductId);
    }

    [Fact]
    public void Cart_add_summary_uses_persian_digits()
    {
        Assert.Equal("از ۵ کالا ۴ اضافه شد و ۱ اضافه نشد.", AssistantCartAddSummary.Format(4, 1));
        Assert.Equal("از ۲ کالا ۲ اضافه شد.", AssistantCartAddSummary.Format(2, 0));
    }

    [Fact]
    public void Stock_counts_are_removed_from_tool_json_and_error_text()
    {
        string json = """
            {"success":true,"items":[{"name":"روغن","available":11127,"availableQuantity":12,"quantity":2,"orderabilityStatus":"orderable_for_requested_quantity"}],"message":"موجودی ۱۹ کافی نیست"}
            """;

        string redacted = AssistantStockPrivacy.Redact("check_availability", json);

        Assert.DoesNotContain("11127", redacted, StringComparison.Ordinal);
        Assert.DoesNotContain("availableQuantity", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("quantity", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("orderabilityStatus", redacted, StringComparison.Ordinal);
        Assert.DoesNotContain("موجودی ۱۹", redacted, StringComparison.Ordinal);
        Assert.DoesNotContain("19", AssistantStockPrivacy.RedactText("موجودی ۱۹"), StringComparison.Ordinal);
    }

    [Fact]
    public void Incoming_stock_quantity_is_not_exposed()
    {
        string json = """{"items":[{"productId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","quantity":40,"lotNumber":"L1","expectedAtUtc":"2026-12-20T00:00:00Z"}]}""";
        string redacted = AssistantStockPrivacy.Redact("list_incoming_stock", json);

        Assert.DoesNotContain("quantity", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("lotNumber", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("expectedAtUtc", redacted, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pricing_resolve_chunks_at_100_and_reuses_the_request_cache()
    {
        var pricing = new FakePricingApi();
        AssistantProductHit[] products =
        [
            .. Enumerable.Range(0, 101).Select(index => new AssistantProductHit(
                Guid.NewGuid(),
                "کالا",
                null,
                1m,
                true))
        ];

        var customerId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        using (AssistantRequestCache.Enter())
        {
            await AssistantPricingQueries.ApplyOffersAsync(
                pricing,
                "token",
                customerId,
                storeId,
                userId,
                products,
                CancellationToken.None);

            Assert.Equal([100, 1], pricing.ResolveBatchSizes);

            await AssistantPricingQueries.ApplyOffersAsync(
                pricing,
                "token",
                customerId,
                storeId,
                userId,
                products,
                CancellationToken.None);

            Assert.True(AssistantRequestCache.Current!.PricingHits >= 101);
        }

        Assert.Equal(2, pricing.ResolveBatchSizes.Count);
    }
}