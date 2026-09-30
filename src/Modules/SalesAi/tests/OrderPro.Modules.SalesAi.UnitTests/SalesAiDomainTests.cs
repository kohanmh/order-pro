using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.UnitTests;

public sealed class SalesAiDomainTests
{
    [Fact]
    public void Policy_and_opportunity_require_identity()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(SalesPolicy.Create(" ", "{}", now).IsFailure);
        Assert.True(SalesPolicy.Create("upsell", null, now).IsSuccess);

        Assert.True(SalesOpportunity.Open(Guid.Empty, null, "title", 1m, now).IsFailure);
        SalesOpportunity opportunity = SalesOpportunity.Open(Guid.NewGuid(), null, "restock", 0.8m, now).Value;
        Assert.True(opportunity.Accept().IsSuccess);
        Assert.True(opportunity.Dismiss().IsFailure);
    }

    [Fact]
    public void Offer_accept_requires_approval()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        PersonalizedOffer offer = PersonalizedOffer.Propose(Guid.NewGuid(), Guid.NewGuid(), 10m, now).Value;
        Assert.True(offer.Accept().IsSuccess);

        PersonalizedOffer pending = PersonalizedOffer.Propose(Guid.NewGuid(), Guid.NewGuid(), 10m, now).Value;
        Assert.True(pending.RequestManagerApproval().IsSuccess);
        Assert.True(pending.Accept().IsFailure);
        Assert.True(pending.ManagerApprove().IsSuccess);
        Assert.True(pending.Accept().IsSuccess);

        PersonalizedOffer rejected = PersonalizedOffer.Propose(Guid.NewGuid(), Guid.NewGuid(), 10m, now).Value;
        Assert.True(rejected.RequestManagerApproval().IsSuccess);
        Assert.True(rejected.ManagerReject().IsSuccess);
        Assert.True(rejected.Accept().IsFailure);
        Assert.True(PersonalizedOffer.Propose(Guid.NewGuid(), Guid.NewGuid(), -1m, now).IsFailure);
    }

    [Fact]
    public void Visit_and_briefing_enforce_windows_and_publish()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(VisitSlot.Schedule(Guid.Empty, null, now, now.AddHours(1)).IsFailure);
        Assert.True(VisitSlot.Schedule(Guid.NewGuid(), null, now, now).IsFailure);

        VisitSlot visit = VisitSlot.Schedule(Guid.NewGuid(), Guid.NewGuid(), now, now.AddHours(1)).Value;
        Assert.True(visit.MarkDraftReady("[1]", now).IsSuccess);
        Assert.True(visit.Complete().IsSuccess);
        Assert.True(visit.Cancel().IsFailure);

        DailySalesBriefing briefing = DailySalesBriefing.Write(Guid.NewGuid(), DateOnly.FromDateTime(now), "plan", now).Value;
        briefing.Publish();
        Assert.True(briefing.IsPublished);
        briefing.Unpublish();
        Assert.False(briefing.IsPublished);
        Assert.True(DailySalesBriefing.Write(Guid.NewGuid(), DateOnly.FromDateTime(now), "  ", now).IsFailure);
    }
}
