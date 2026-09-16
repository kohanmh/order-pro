using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class LegacyFieldSalesBehaviorParityTests
{
    [Fact]
    public void SalesLineAndCategoryRestrictionsIntersectWithoutDuplicates()
    {
        var shared = Guid.NewGuid();
        var lineOnly = Guid.NewGuid();
        var categoryOnly = Guid.NewGuid();
        IReadOnlySet<Guid>? result = SalesLineAccessPolicy.Resolve(
            true,
            true,
            true,
            [shared, shared, lineOnly],
            new HashSet<Guid> { shared, categoryOnly });
        Assert.Equal(new[] { shared }, result);
        Assert.True(SalesLineAccessPolicy.CanOrder(shared, result));
        Assert.False(SalesLineAccessPolicy.CanOrder(lineOnly, result));
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void MissingActiveVisitorOrLineLeavesCatalogueUnrestricted(bool authenticated, bool visitor, bool line)
    {
        Assert.Null(SalesLineAccessPolicy.Resolve(authenticated, visitor, line, [Guid.NewGuid()]));
    }

    [Fact]
    public void RecheckReplacesEvidenceButPreservesFirstArrival()
    {
        DateTime now = DateTime.UtcNow;
        RouteVisit visit = FieldSalesFactory.PlanVisit(date: DateOnly.FromDateTime(now), now: now);
        Assert.True(visit.CheckIn(
            new VisitVerificationResult(false, "unverified", "none", null, "{}"),
            null,
            null,
            now).IsSuccess);
        Assert.True(visit.CheckIn(
            new VisitVerificationResult(true, "verified", "qr", null, "{}"),
            null,
            null,
            now.AddMinutes(2)).IsSuccess);
        Assert.Equal(now, visit.StartedAtUtc);
        Assert.Equal("verified", visit.Verification);
        Assert.Equal("qr", visit.VerificationStrength);
    }

    [Fact]
    public void CompletionTruncatesLongNoteAndRejectsUnknownOrRepeatedOutcome()
    {
        DateTime now = DateTime.UtcNow;
        RouteVisit visit = FieldSalesFactory.PlanVisit(date: DateOnly.FromDateTime(now), now: now);
        Assert.True(visit.Start(now).IsSuccess);
        Assert.True(visit.Complete("unknown", null, null, now).IsFailure);
        Assert.True(visit.Complete("no_order", new string('x', 400), null, now).IsSuccess);
        Assert.Equal(300, visit.OutcomeNote.Length);
        Assert.True(visit.Complete("no_order", null, null, now).IsFailure);
    }
}
