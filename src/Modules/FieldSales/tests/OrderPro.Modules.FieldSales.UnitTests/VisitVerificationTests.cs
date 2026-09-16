using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class VisitVerificationTests
{
    [Fact]
    public void SupervisorOverridePreservesOriginalEvidenceInAuditDetail()
    {
        DateTime now = DateTime.UtcNow;
        RouteVisit visit = FieldSalesFactory.PlanVisit(date: DateOnly.FromDateTime(now), now: now, clientKey: "override-test");
        Assert.True(visit.CheckIn(
            new VisitVerificationResult(false, "unverified", "none", null, "{\"reasons\":[\"gps_failed\"]}"),
            null,
            null,
            now).IsSuccess);

        Assert.True(visit.OverrideVerification(Guid.NewGuid(), "بازبینی حضوری سرپرست", now.AddMinutes(1)).IsSuccess);

        Assert.Equal("overridden", visit.Verification);
        using var detail = System.Text.Json.JsonDocument.Parse(visit.VerificationDetail);
        Assert.Contains("gps_failed", detail.RootElement.GetProperty("originalEvidence").GetString(), StringComparison.Ordinal);
        Assert.Equal("بازبینی حضوری سرپرست", detail.RootElement.GetProperty("overrideReason").GetString());
    }

    [Fact]
    public void AnyPolicyAcceptsGpsWithinConfiguredRadius()
    {
        VisitVerificationPolicy policy = FieldSalesFactory.Policy(name: "default", gps: true, distance: 150, nfc: true, isDefault: true);
        RouteStore stop = FieldSalesFactory.Stop(latitude: 35.6892m, longitude: 51.3890m, nfcTagUid: "shop-tag", qrCode: null);
        VisitVerificationResult result = VisitVerificationEngine.Evaluate(
            policy,
            stop,
            new VisitEvidence(35.6893m, 51.3891m, null, null, null));
        Assert.True(result.Verified);
        Assert.Equal("gps", result.Strength);
        Assert.InRange(result.DistanceMeters!.Value, 1, 150);
    }

    [Fact]
    public void AllPolicyFailsWhenOneEnabledSignalIsUnavailable()
    {
        VisitVerificationPolicy policy = FieldSalesFactory.Policy(
            name: "strict",
            gps: true,
            nfc: true,
            mode: VerificationMode.All,
            isDefault: true);
        RouteStore stop = FieldSalesFactory.Stop(latitude: 35m, longitude: 51m, nfcTagUid: "shop-tag", qrCode: null);
        VisitVerificationResult result = VisitVerificationEngine.Evaluate(
            policy,
            stop,
            new VisitEvidence(35m, 51m, null, null, null));
        Assert.False(result.Verified);
        Assert.Equal("unverified", result.Status);
    }

    [Fact]
    public void CheckInRetryReplacesEvidenceButPreservesFirstArrival()
    {
        RouteVisit visit = FieldSalesFactory.PlanVisit(sequence: 0);
        DateTime first = DateTime.UtcNow;
        Assert.True(visit.CheckIn(new VisitVerificationResult(true, "verified", "gps", 10, "{}"), 35m, 51m, first).IsSuccess);
        Assert.True(visit.CheckIn(
            new VisitVerificationResult(false, "unverified", "none", null, "{}"),
            1m,
            2m,
            first.AddMinutes(5)).IsSuccess);
        Assert.Equal(first, visit.StartedAtUtc);
        Assert.Equal("unverified", visit.Verification);
        Assert.Equal(1m, visit.CheckInLatitude);
    }

    [Fact]
    public void NoSignalsConfiguredIsExplicitlyNotRequired()
    {
        VisitVerificationPolicy policy = FieldSalesFactory.Policy(
            name: "none",
            gps: false,
            nfc: false,
            qr: false,
            mode: VerificationMode.All,
            isDefault: true);
        RouteStore stop = FieldSalesFactory.Value(RouteStore.Create(Guid.NewGuid(), Guid.NewGuid(), 0));
        VisitVerificationResult result = VisitVerificationEngine.Evaluate(
            policy,
            stop,
            new VisitEvidence(null, null, null, null, null));
        Assert.True(result.Verified);
        Assert.Equal("not_required", result.Status);
        Assert.Equal("none", result.Strength);
    }

    [Fact]
    public void CryptographicNfcWinsStrengthAndWrongQrFailsAllPolicy()
    {
        VisitVerificationPolicy policy = FieldSalesFactory.Policy(
            name: "physical",
            gps: false,
            nfc: true,
            qr: true,
            mode: VerificationMode.All,
            isDefault: true);
        RouteStore stop = FieldSalesFactory.Stop(latitude: null, longitude: null, nfcTagUid: "tag-1", qrCode: "qr-1");
        VisitVerificationResult verified = VisitVerificationEngine.Evaluate(
            policy,
            stop,
            new VisitEvidence(null, null, "tag-1", true, "qr-1"));
        Assert.True(verified.Verified);
        Assert.Equal("nfc_crypto", verified.Strength);
        VisitVerificationResult rejected = VisitVerificationEngine.Evaluate(
            policy,
            stop,
            new VisitEvidence(null, null, "tag-1", false, "wrong"));
        Assert.False(rejected.Verified);
        Assert.Contains("nfc", rejected.DetailJson, StringComparison.Ordinal);
        Assert.Contains("qr", rejected.DetailJson, StringComparison.Ordinal);
    }

    [Fact]
    public void InvalidGpsIsUnavailableAndPlainNfcCanSatisfyAnyPolicy()
    {
        VisitVerificationPolicy policy = FieldSalesFactory.Policy(
            name: "fallback",
            gps: true,
            nfc: true,
            isDefault: true);
        RouteStore stop = FieldSalesFactory.Stop(latitude: 35m, longitude: 51m, nfcTagUid: "tag-1", qrCode: null);
        VisitVerificationResult result = VisitVerificationEngine.Evaluate(
            policy,
            stop,
            new VisitEvidence(100m, 200m, "tag-1", null, null));
        Assert.True(result.Verified);
        Assert.Equal("nfc_plain", result.Strength);
        Assert.Null(result.DistanceMeters);
    }
}
