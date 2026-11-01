using OrderPro.Modules.SalesAi.Application.Policies;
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
        var storeId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        SalesOpportunity opportunity = SalesOpportunity.Open(
            Guid.NewGuid(),
            null,
            "restock",
            0.8m,
            now,
            storeId,
            userId,
            OpportunityType.Replenish,
            "low stock",
            "{}",
            now.AddDays(1),
            "admin").Value;
        Assert.Equal(storeId, opportunity.StoreId);
        Assert.Equal(userId, opportunity.UserId);
        Assert.Equal("low stock", opportunity.Reason);
        Assert.Equal("admin", opportunity.Source);
        var nextStore = Guid.NewGuid();
        Assert.True(opportunity.Update(
            opportunity.CustomerId,
            null,
            "restock",
            0.9m,
            nextStore,
            userId,
            OpportunityType.Winback,
            "updated reason",
            "{}",
            now.AddDays(2),
            "crm").IsSuccess);
        Assert.Equal(nextStore, opportunity.StoreId);
        Assert.Equal("updated reason", opportunity.Reason);
        Assert.Equal("crm", opportunity.Source);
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

        PersonalizedOffer customerRejected = PersonalizedOffer.Propose(
            Guid.NewGuid(),
            Guid.NewGuid(),
            10m,
            now).Value;
        Assert.True(customerRejected.Reject(now.AddMinutes(1)).IsSuccess);
        Assert.Equal(OfferStatus.Rejected, customerRejected.Status);
        Assert.True(customerRejected.Accept().IsFailure);
        Assert.True(PersonalizedOffer.Propose(Guid.NewGuid(), Guid.NewGuid(), -1m, now).IsFailure);
        PersonalizedOffer withoutProduct = PersonalizedOffer.Propose(
            Guid.NewGuid(),
            null,
            0m,
            now,
            status: OfferStatus.Active).Value;
        Assert.Equal(Guid.Empty, withoutProduct.ProductId);
        Assert.Equal(OfferStatus.Active, withoutProduct.Status);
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

    [Fact]
    public void Typed_policy_json_enforces_discount_and_daily_cap()
    {
        SalesPolicyRules rules = SalesPolicyRulesParser.Parse(
            """{"code":"upsell","priority":100,"maxDiscountPercent":15,"maxOffersPerDay":2}""");
        Assert.Equal("upsell", rules.Code);
        Assert.Equal(100, rules.Priority);
        Assert.Equal(15m, rules.MaxDiscountPercent);
        Assert.Equal(2, rules.MaxOffersPerDay);

        decimal discount = SalesPolicyEvaluator.DiscountPercent(1000m, 800m, null);
        Assert.Equal(20m, discount);
        Assert.True(SalesPolicyEvaluator.DiscountAllowed(rules, discount).IsFailure);
        Assert.Equal("SalesAi.PolicyBlocked", SalesPolicyEvaluator.DiscountAllowed(rules, discount).Error.Code);
        Assert.True(SalesPolicyEvaluator.DiscountAllowed(rules, 10m).IsSuccess);
        Assert.Equal(10m, SalesPolicyEvaluator.DiscountPercent(1000m, 0m, 10m));
        (decimal boundedPrice, decimal boundedPercent) = SalesPolicyEvaluator.BoundOfferPrice(rules, 1000m, 0m, 100m);
        Assert.Equal(850m, boundedPrice);
        Assert.Equal(15m, boundedPercent);
        Assert.True(SalesPolicyEvaluator.DailyCapAllowed(rules, 2).IsFailure);
        Assert.True(SalesPolicyEvaluator.DailyCapAllowed(rules, 1).IsSuccess);

        var blocked = SalesDecision.Record(
            SalesDecisionKind.Offer,
            Guid.NewGuid(),
            Guid.NewGuid(),
            SalesDecisionOutcome.Blocked,
            "policy-blocked: discount exceeds cap",
            new DateTime(2026, 10, 13, 8, 0, 0, DateTimeKind.Utc));
        Assert.Equal(SalesDecisionOutcome.Blocked, blocked.Outcome);
        Assert.Contains("policy-blocked", blocked.Reason, StringComparison.Ordinal);
    }
}
