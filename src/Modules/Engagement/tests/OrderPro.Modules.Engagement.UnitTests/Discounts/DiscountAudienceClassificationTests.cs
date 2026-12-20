using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountAudienceClassificationTests
{
    [Fact]
    public void Missing_customer_row_does_not_make_a_restricted_scheme_public()
    {
        var restricted = Guid.NewGuid();
        var publicScheme = Guid.NewGuid();
        IReadOnlyDictionary<Guid, bool> audience = DiscountAudienceClassification.FromRestrictedRows(
            [restricted, publicScheme],
            [new DiscountAudienceClassification.AudienceRow(restricted, CustomerMatched: false)]);

        Assert.True(audience.ContainsKey(restricted));
        Assert.False(audience[restricted]);
        Assert.False(DiscountAudienceClassification.IsEligible(audience, restricted));
        Assert.True(DiscountAudienceClassification.IsPublic(audience, publicScheme));
        Assert.True(DiscountAudienceClassification.IsEligible(audience, publicScheme));
    }

    [Fact]
    public void Matched_customer_keeps_the_restricted_scheme()
    {
        var restricted = Guid.NewGuid();
        IReadOnlyDictionary<Guid, bool> audience = DiscountAudienceClassification.FromRestrictedRows(
            [restricted],
            [new DiscountAudienceClassification.AudienceRow(restricted, CustomerMatched: true)]);

        Assert.True(DiscountAudienceClassification.IsEligible(audience, restricted));
        Assert.False(DiscountAudienceClassification.IsPublic(audience, restricted));
    }
}
