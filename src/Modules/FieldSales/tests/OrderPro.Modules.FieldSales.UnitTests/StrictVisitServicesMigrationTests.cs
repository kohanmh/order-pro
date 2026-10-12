using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.Planning;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class StrictVisitServicesMigrationTests
{
    [Fact]
    public void DoorwayCheckInIsVerified()
    {
        (VisitVerificationResult result, RouteVisit _) = Evaluate(gps: true, evidence: new(35.7001m, 51.4001m, null, null, null));
        Assert.True(result.Verified);
        Assert.Equal("verified", result.Status);
    }

    [Fact]
    public void DistantCheckInIsRecordedUnverified()
    {
        (VisitVerificationResult result, RouteVisit visit) = Evaluate(gps: true, evidence: new(35.75m, 51.4m, null, null, null));
        Assert.True(visit.CheckIn(result, 35.75m, 51.4m, DateTime.UtcNow).IsSuccess);
        Assert.False(result.Verified);
        Assert.Equal("in_progress", visit.Status);
        Assert.True(result.DistanceMeters > 5000);
    }

    [Fact]
    public void WrongNfcTagIsRejected()
    {
        (VisitVerificationResult result, RouteVisit _) = Evaluate(nfc: true, evidence: new(null, null, "TAG-OTHER", null, null));
        Assert.False(result.Verified);
        Assert.Contains("nfc", Array(result, "failed"));
    }

    [Fact]
    public void QrWhitespaceIsForgiven()
    {
        (VisitVerificationResult result, RouteVisit _) = Evaluate(qr: true, evidence: new(null, null, null, null, "  QR-1 "));
        Assert.True(result.Verified);
    }

    [Fact]
    public void NonsenseCoordinateIsUnavailable()
    {
        (VisitVerificationResult result, RouteVisit _) = Evaluate(gps: true, evidence: new(null, null, null, null, null));
        Assert.Contains("gps", Array(result, "unavailable"));
        Assert.Empty(Array(result, "failed"));
    }

    [Fact]
    public void OutOfRangeCoordinateIsUnavailable()
    {
        (VisitVerificationResult result, RouteVisit _) = Evaluate(gps: true, evidence: new(999m, 999m, null, null, null));
        Assert.Contains("gps", Array(result, "unavailable"));
        Assert.Empty(Array(result, "failed"));
    }

    [Fact]
    public void AnySignalSufficesInLenientMode()
    {
        (VisitVerificationResult result, RouteVisit _) = Evaluate(gps: true, nfc: true, qr: true, evidence: new(null, null, null, null, "QR-1"));
        Assert.True(result.Verified);
    }

    [Fact]
    public void StrictModeRequiresAllSignals()
    {
        (VisitVerificationResult partial, RouteVisit _) = Evaluate(
            gps: true,
            nfc: true,
            qr: true,
            mode: VerificationMode.All,
            evidence: new(null, null, null, null, "QR-1"));
        (VisitVerificationResult full, _) = Evaluate(
            gps: true,
            nfc: true,
            qr: true,
            mode: VerificationMode.All,
            evidence: new(35.7001m, 51.4001m, "TAG-1", null, "QR-1"));
        Assert.False(partial.Verified);
        Assert.True(full.Verified);
    }

    [Fact]
    public void NoEnabledPolicyRecordsNotRequired()
    {
        (VisitVerificationResult result, RouteVisit visit) = Evaluate(evidence: new(null, null, null, null, null));
        Assert.True(visit.CheckIn(result, null, null, DateTime.UtcNow).IsSuccess);
        Assert.Equal("not_required", result.Status);
        Assert.Equal("not_required", visit.Verification);
    }

    [Fact]
    public void RecheckReplacesEvidence()
    {
        (_, RouteVisit visit) = Evaluate(gps: true, evidence: new(35.75m, 51.4m, null, null, null));
        (VisitVerificationResult far, RouteVisit _) = Evaluate(gps: true, evidence: new(35.75m, 51.4m, null, null, null));
        Assert.True(visit.CheckIn(far, 35.75m, 51.4m, DateTime.UtcNow).IsSuccess);
        (VisitVerificationResult near, _) = Evaluate(gps: true, evidence: new(35.7001m, 51.4001m, null, null, null));
        Assert.True(visit.CheckIn(near, 35.7001m, 51.4001m, DateTime.UtcNow.AddMinutes(1)).IsSuccess);
        Assert.True(near.Verified);
        Assert.True(visit.CheckInDistanceMeters < 150);
    }

    [Fact]
    public void UnknownOutcomeIsRejected()
    {
        RouteVisit visit = Visit();
        Assert.True(visit.Complete("whatever", null, null, DateTime.UtcNow).IsFailure);
    }

    [Fact]
    public void CompletingTwiceIsRejected()
    {
        RouteVisit visit = Visit();
        Assert.True(visit.Complete("no_order", null, null, DateTime.UtcNow).IsSuccess);
        Assert.True(visit.Complete("ordered", null, null, DateTime.UtcNow).IsFailure);
    }

    [Fact]
    public void CompletionWithoutCheckInIsUnverified()
    {
        RouteVisit visit = Visit();
        Assert.True(visit.Complete("closed", null, null, DateTime.UtcNow).IsSuccess);
        Assert.Equal("unverified", visit.Verification);
        Assert.NotNull(visit.StartedAtUtc);
    }

    [Fact]
    public void LongCompletionNoteIsTruncated()
    {
        RouteVisit visit = Visit();
        Assert.True(visit.Complete("no_order", new string('x', 500), null, DateTime.UtcNow).IsSuccess);
        Assert.Equal(300, visit.OutcomeNote.Length);
    }

    [Fact]
    public void DailySummaryCountsOutcomes()
    {
        RouteVisit visit = Visit();
        Assert.True(visit.Complete("ordered", null, Guid.NewGuid(), DateTime.UtcNow).IsSuccess);
        DailyVisitCounts value = DailyVisitSummaryPolicy.Summarize([visit]);
        Assert.Equal(new DailyVisitCounts(1, 1, 0, 1, 1), value);
    }

    [Fact]
    public void OrderedOutcomeWithoutOrderIsRejected()
    {
        RouteVisit visit = Visit();
        Result missing = visit.Complete("ordered", null, null, DateTime.UtcNow);
        Assert.True(missing.IsFailure);
        Assert.Equal(SalesRouteErrors.OrderRequired.Code, missing.Error.Code);
        Result empty = visit.Complete("ordered", null, Guid.Empty, DateTime.UtcNow);
        Assert.True(empty.IsFailure);
        Assert.Equal(SalesRouteErrors.OrderRequired.Code, empty.Error.Code);
    }

    [Fact]
    public void VisitorIsNotCustomerMember()
    {
        VisitorRouteAccessScope scope = Scope();
        Assert.False(scope.IsCustomerMember);
        Assert.True(scope.IsFieldVisitor);
        Assert.NotEmpty(scope.StoreIds);
    }

    [Fact]
    public void VisitorNeverReachesWallet() => Assert.False(Scope().CanViewWallet);

    [Fact]
    public void VisitorNeverSeesAllFinancialsOrOrders()
    {
        VisitorRouteAccessScope scope = Scope();
        Assert.False(scope.CanViewAllFinancials);
        Assert.False(scope.CanViewAllOrders);
    }

    [Fact]
    public void VisitorReachesStoresOnRoute()
    {
        (Guid store, VisitorRouteAccessScope scope) = ScopeWithStore();
        Assert.True(VisitorRouteAccessPolicy.CanOpenStore(scope, store));
    }

    [Fact]
    public void VisitorCannotReachStoreOffRoute()
    {
        (_, VisitorRouteAccessScope scope) = ScopeWithStore();
        Assert.False(VisitorRouteAccessPolicy.CanOpenStore(scope, Guid.NewGuid()));
    }

    [Fact]
    public void RemovingScheduleWithdrawsAccess()
    {
        var store = Guid.NewGuid();
        VisitorRouteAccessScope scope = VisitorRouteAccessPolicy.Resolve(true, [Grant(store, schedule: false)]);
        Assert.Empty(scope.StoreIds);
        Assert.Empty(scope.CustomerIds);
    }

    [Fact]
    public void DeactivatingVisitorWithdrawsAccess()
    {
        var store = Guid.NewGuid();
        VisitorRouteAccessScope scope = VisitorRouteAccessPolicy.Resolve(false, [Grant(store)]);
        Assert.False(scope.IsFieldVisitor);
        Assert.Empty(scope.StoreIds);
    }

    [Fact]
    public void VisitorCanSwitchToRouteCustomers() => Assert.Single(Scope().CustomerIds);

    [Fact]
    public void PlainUserGainsNoAccess()
    {
        VisitorRouteAccessScope scope = VisitorRouteAccessPolicy.Resolve(false, []);
        Assert.False(scope.IsFieldVisitor);
        Assert.Empty(scope.CustomerIds);
        Assert.Empty(scope.StoreIds);
    }

    [Fact]
    public void VisitorSeesOrdersForOwnStoresOnly()
    {
        (Guid store, VisitorRouteAccessScope scope) = ScopeWithStore();
        Assert.True(VisitorRouteAccessPolicy.CanViewOrder(scope, store));
        Assert.False(VisitorRouteAccessPolicy.CanViewOrder(scope, Guid.NewGuid()));
    }

    [Fact]
    public void StorelessOrderIsNotExposed() => Assert.False(VisitorRouteAccessPolicy.CanViewOrder(Scope(), null));

    private static (VisitVerificationResult Result, RouteVisit Visit) Evaluate(
        bool gps = false,
        bool nfc = false,
        bool qr = false,
        VerificationMode mode = VerificationMode.Any,
        VisitEvidence? evidence = null)
    {
        VisitVerificationPolicy policy = FieldSalesFactory.Policy("test", gps, 150, nfc, qr, mode, true, true);
        RouteStore stop = FieldSalesFactory.Stop(nfcTagUid: "TAG-1", qrCode: "QR-1");
        RouteVisit visit = FieldSalesFactory.PlanVisit(
            routeId: stop.RouteId,
            storeId: stop.StoreId,
            customerId: stop.CustomerId,
            date: new DateOnly(2026, 8, 8),
            sequence: 0,
            clientKey: "strict");
        return (VisitVerificationEngine.Evaluate(policy, stop, evidence ?? new(null, null, null, null, null)), visit);
    }

    private static string[] Array(VisitVerificationResult result, string name)
    {
        using var json = JsonDocument.Parse(result.DetailJson);
        return json.RootElement.GetProperty(name).EnumerateArray().Select(x => x.GetString()!).ToArray();
    }

    private static RouteVisit Visit() =>
        FieldSalesFactory.PlanVisit(date: new DateOnly(2026, 8, 8), sequence: 0, clientKey: "strict");

    private static VisitorRouteGrant Grant(Guid store, bool schedule = true) =>
        new(Guid.NewGuid(), store, schedule, true, true, true);

    private static VisitorRouteAccessScope Scope() => VisitorRouteAccessPolicy.Resolve(true, [Grant(Guid.NewGuid())]);

    private static (Guid Store, VisitorRouteAccessScope Scope) ScopeWithStore()
    {
        var store = Guid.NewGuid();
        return (store, VisitorRouteAccessPolicy.Resolve(true, [Grant(store)]));
    }
}
