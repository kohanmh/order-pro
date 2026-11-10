using OrderPro.Modules.SalesAi.Domain;
using OrderPro.Modules.SalesAi.Domain.Offers;

namespace OrderPro.Modules.SalesAi.UnitTests.Offers;

public sealed class PersonalizedOfferLifecycleTests
{
    [Fact]
    public void Expired_offer_cannot_be_accepted_or_applied()
    {
        DateTime now = new(2026, 11, 8, 10, 0, 0, DateTimeKind.Utc);
        PersonalizedOffer offer = PersonalizedOffer.Propose(
            Guid.NewGuid(),
            Guid.NewGuid(),
            800m,
            now,
            expiresAtUtc: now.AddMinutes(-1)).Value;

        Assert.True(offer.Expire().IsSuccess);
        Assert.Equal(OfferStatus.Expired, offer.Status);
        Assert.True(offer.Accept().IsFailure);
        Assert.True(offer.Apply(now).IsFailure);
    }

    [Fact]
    public void Apply_is_idempotency_safe_at_domain_boundary()
    {
        DateTime now = new(2026, 11, 8, 10, 0, 0, DateTimeKind.Utc);
        PersonalizedOffer offer = PersonalizedOffer.Propose(
            Guid.NewGuid(),
            Guid.NewGuid(),
            800m,
            now).Value;

        Assert.True(offer.Accept().IsSuccess);
        Assert.True(offer.Apply(now.AddMinutes(1)).IsSuccess);
        Assert.Equal(OfferStatus.Applied, offer.Status);
        DateTime appliedAt = offer.AppliedAtUtc ?? DateTime.MinValue;
        Assert.True(offer.Apply(now.AddMinutes(2)).IsSuccess);
        Assert.Equal(OfferStatus.Applied, offer.Status);
        Assert.Equal(appliedAt, offer.AppliedAtUtc);
    }
}
