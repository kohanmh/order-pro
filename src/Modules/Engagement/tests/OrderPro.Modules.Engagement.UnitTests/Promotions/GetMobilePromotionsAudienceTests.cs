using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.UnitTests.Promotions;

public sealed class GetMobilePromotionsAudienceTests
{
    private static readonly DateTime At = new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ResolveAudience_maps_storefront_statuses_to_discount_errors()
    {
        Assert.Equal(
            DiscountErrors.CustomerNotFound.Code,
            GetMobilePromotionsQueryHandler.ResolveAudience(
                new CustomerStorefrontAudienceLookup(CustomerStorefrontAudienceStatus.CustomerNotFound, null))
                .Error.Code);

        Assert.Equal(
            DiscountErrors.StoreNotAllowed.Code,
            GetMobilePromotionsQueryHandler.ResolveAudience(
                new CustomerStorefrontAudienceLookup(CustomerStorefrontAudienceStatus.StoreNotAllowed, null))
                .Error.Code);

        Assert.Equal(
            DiscountErrors.AudienceUnavailable.Code,
            GetMobilePromotionsQueryHandler.ResolveAudience(
                new CustomerStorefrontAudienceLookup(CustomerStorefrontAudienceStatus.Unavailable, null))
                .Error.Code);

        var audience = new CustomerStorefrontAudience(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [],
            []);
        Result<CustomerStorefrontAudience> ok = GetMobilePromotionsQueryHandler.ResolveAudience(
            new CustomerStorefrontAudienceLookup(CustomerStorefrontAudienceStatus.Accessible, audience));
        Assert.True(ok.IsSuccess);
        Assert.Equal(audience.CustomerId, ok.Value.CustomerId);
    }

    [Fact]
    public void AudienceMatches_keeps_universal_and_matching_targeted_schemes()
    {
        var customerA = Guid.NewGuid();
        var customerB = Guid.NewGuid();
        var category = Guid.NewGuid();

        DiscountCandidate universal = Candidate(Scheme("u"), customerIds: []);
        DiscountCandidate forA = Candidate(Scheme("a"), customerIds: [customerA]);
        DiscountCandidate forCategory = Candidate(
            Scheme("c"),
            customerIds: [],
            customerCategoryIds: [category]);

        var audienceA = new DiscountAudience(
            customerA,
            new HashSet<Guid> { category },
            new HashSet<Guid>(),
            null,
            []);
        var audienceB = new DiscountAudience(
            customerB,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            null,
            []);

        Assert.True(DiscountAudiencePolicy.Matches(universal, audienceA));
        Assert.True(DiscountAudiencePolicy.Matches(forA, audienceA));
        Assert.False(DiscountAudiencePolicy.Matches(forA, audienceB));
        Assert.True(DiscountAudiencePolicy.Matches(forCategory, audienceA));
        Assert.False(DiscountAudiencePolicy.Matches(forCategory, audienceB));
    }

    [Fact]
    public void Offer_eligibility_requires_at_least_one_store_product_when_scheme_lists_products()
    {
        var offered = Guid.NewGuid();
        var missing = Guid.NewGuid();
        DiscountCandidate withOffer = Candidate(Scheme("p"), productIds: [offered, missing]);
        DiscountCandidate withoutOffer = Candidate(Scheme("x"), productIds: [missing]);
        DiscountCandidate open = Candidate(Scheme("o"), productIds: []);

        Assert.True(GetMobilePromotionsQueryHandler.IsOfferEligible(
            withOffer, new HashSet<Guid> { offered }, new HashSet<Guid>()));
        Assert.False(GetMobilePromotionsQueryHandler.IsOfferEligible(
            withoutOffer, new HashSet<Guid> { offered }, new HashSet<Guid>()));
        Assert.True(GetMobilePromotionsQueryHandler.IsOfferEligible(
            open, new HashSet<Guid>(), new HashSet<Guid>()));
    }

    [Fact]
    public void Vendor_only_scheme_requires_store_vendor_assignment()
    {
        var vendor = Guid.NewGuid();
        DiscountCandidate vendorScheme = Candidate(Scheme("v"), vendorIds: [vendor]);

        Assert.False(GetMobilePromotionsQueryHandler.IsOfferEligible(
            vendorScheme, new HashSet<Guid>(), new HashSet<Guid>()));
        Assert.True(GetMobilePromotionsQueryHandler.IsOfferEligible(
            vendorScheme, new HashSet<Guid>(), new HashSet<Guid> { vendor }));
    }

    [Fact]
    public void Multi_tier_response_clears_single_step_discount_value()
    {
        Discount scheme = Scheme("ladder");
        var productId = Guid.NewGuid();
        DiscountTier low = OrderPro.Modules.Engagement.UnitTests.Discounts.VolumeTierFixtures.Percent(
            scheme.Id, 1, 5, 3m, 1, VolumeCalculationBasis.Unit, productId);
        DiscountTier high = OrderPro.Modules.Engagement.UnitTests.Discounts.VolumeTierFixtures.Percent(
            scheme.Id, 6, null, 7m, 2, VolumeCalculationBasis.Unit, productId);

        DiscountCandidate candidate = new(
            scheme,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            [low, high]);

        var discovery = new OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions.PromotionDiscoveryResponse(
            scheme.Id,
            scheme.Name,
            scheme.Category.ToString(),
            "ladder",
            null,
            false,
            null,
            scheme.ValueKind.ToString(),
            3m,
            3m,
            0m,
            false,
            0m,
            1,
            0m,
            0,
            null,
            true,
            "auto",
            [],
            []);

        MobilePromotionResponse response = GetMobilePromotionsQueryHandler.ToMobileResponse(
            candidate,
            discovery,
            new Dictionary<Guid, string>(),
            new HashSet<Guid>(),
            imagePath: "https://cdn.example/discounts/a.webp");

        Assert.Equal(0m, response.DiscountValue);
        Assert.Equal(0m, response.DiscountPercent);
        Assert.Equal(0m, response.DiscountAmount);
        Assert.Equal("ladder", response.Description);
        Assert.Equal("https://cdn.example/discounts/a.webp", response.ImagePath);
    }

    private static Discount Scheme(string code)
    {
        Result<Discount> created = Discount.Create(
            code,
            code.ToUpperInvariant(),
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            3m,
            0,
            0,
            0,
            false,
            false,
            1,
            0,
            null,
            null,
            At);
        Assert.True(created.IsSuccess);
        return created.Value;
    }

    private static DiscountCandidate Candidate(
        Discount scheme,
        IEnumerable<Guid>? customerIds = null,
        IEnumerable<Guid>? customerCategoryIds = null,
        IEnumerable<Guid>? productIds = null,
        IEnumerable<Guid>? vendorIds = null) =>
        new(
            scheme,
            (productIds ?? []).ToHashSet(),
            new HashSet<Guid>(),
            (customerIds ?? []).ToHashSet(),
            (customerCategoryIds ?? []).ToHashSet(),
            new HashSet<Guid>(),
            (vendorIds ?? []).ToHashSet(),
            Array.Empty<DiscountTier>());
}
