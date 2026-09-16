using System.Text.Json;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class LegacyVisitVerificationParityTests
{
    [Fact]
    public void HaversineIsZeroKnownAndSymmetric()
    {
        VisitVerificationResult zero = EvaluateGps(35.7m, 51.4m, 35.7m, 51.4m, 150);
        Assert.Equal(0, zero.DistanceMeters);
        VisitVerificationResult forward = EvaluateGps(35.7m, 51.4m, 35.7001m, 51.4m, 150);
        VisitVerificationResult reverse = EvaluateGps(35.7001m, 51.4m, 35.7m, 51.4m, 150);
        Assert.InRange(forward.DistanceMeters!.Value, 10, 12);
        Assert.Equal(forward.DistanceMeters, reverse.DistanceMeters);
    }

    [Fact]
    public void GpsBoundaryAndUnavailableCasesRemainDistinct()
    {
        VisitVerificationResult far = EvaluateGps(35.72m, 51.4m, 35.7m, 51.4m, 150);
        Assert.False(far.Verified);
        Assert.True(far.DistanceMeters > 2000);
        VisitVerificationResult boundary = EvaluateGps(35.72m, 51.4m, 35.7m, 51.4m, far.DistanceMeters.Value + 1);
        Assert.True(boundary.Verified);
        VisitVerificationPolicy policy = FieldSalesFactory.Policy(gps: true, nfc: false, qr: false);
        RouteStore store = Store(35.7m, 51.4m, "TAG", "QR");
        VisitVerificationResult missingDevice = VisitVerificationEngine.Evaluate(
            policy,
            store,
            new VisitEvidence(null, null, null, null, null));
        AssertDetail(missingDevice, "unavailable", "gps");
        VisitVerificationResult missingStore = VisitVerificationEngine.Evaluate(
            policy,
            Store(null, null, "TAG", "QR"),
            new VisitEvidence(35.7m, 51.4m, null, null, null));
        AssertDetail(missingStore, "unavailable", "gps");
        Assert.Null(missingStore.DistanceMeters);
    }

    [Fact]
    public void NfcAndQrApplyStoreMatchingUnavailableAndStrengthRules()
    {
        RouteStore store = Store(35.7m, 51.4m, "TAG", "QR");
        VisitVerificationPolicy nfc = FieldSalesFactory.Policy(gps: false, nfc: true, qr: false);
        Assert.Equal("nfc_plain", VisitVerificationEngine.Evaluate(nfc, store, new VisitEvidence(null, null, "TAG", null, null)).Strength);
        Assert.Equal("nfc_crypto", VisitVerificationEngine.Evaluate(nfc, store, new VisitEvidence(null, null, "TAG", true, null)).Strength);
        AssertDetail(VisitVerificationEngine.Evaluate(nfc, store, new VisitEvidence(null, null, "TAG", false, null)), "failed", "nfc");
        AssertDetail(VisitVerificationEngine.Evaluate(nfc, store, new VisitEvidence(null, null, "OTHER", null, null)), "failed", "nfc");
        AssertDetail(VisitVerificationEngine.Evaluate(nfc, store, new VisitEvidence(null, null, null, null, null)), "unavailable", "nfc");
        Assert.True(VisitVerificationEngine.Evaluate(
            nfc,
            Store(35.7m, 51.4m, "", "QR"),
            new VisitEvidence(null, null, "ANY", null, null)).Verified);

        VisitVerificationPolicy qr = FieldSalesFactory.Policy(gps: false, nfc: false, qr: true);
        Assert.Equal("qr", VisitVerificationEngine.Evaluate(qr, store, new VisitEvidence(null, null, null, null, "QR")).Strength);
        AssertDetail(VisitVerificationEngine.Evaluate(qr, store, new VisitEvidence(null, null, null, null, "OTHER")), "failed", "qr");
        AssertDetail(VisitVerificationEngine.Evaluate(qr, store, new VisitEvidence(null, null, null, null, null)), "unavailable", "qr");
    }

    [Fact]
    public void EveryEnableCombinationHonorsAnyAndAllDecisionTables()
    {
        foreach (bool gps in new[] { false, true })
        {
            foreach (bool nfc in new[] { false, true })
            {
                foreach (bool qr in new[] { false, true })
                {
                    RouteStore store = Store(35.7m, 51.4m, "TAG", "QR");
                    var complete = new VisitEvidence(35.7001m, 51.4001m, "TAG", true, "QR");
                    foreach (VerificationMode mode in new[] { VerificationMode.Any, VerificationMode.All })
                    {
                        VisitVerificationPolicy policy = FieldSalesFactory.Policy(gps: gps, nfc: nfc, qr: qr, mode: mode);
                        VisitVerificationResult success = VisitVerificationEngine.Evaluate(policy, store, complete);
                        Assert.True(success.Verified);
                        Assert.Equal(gps || nfc || qr ? "verified" : "not_required", success.Status);
                        VisitVerificationResult empty = VisitVerificationEngine.Evaluate(
                            policy,
                            store,
                            new VisitEvidence(null, null, null, null, null));
                        Assert.Equal(!(gps || nfc || qr), empty.Verified);
                        Assert.Equal(gps || nfc || qr ? "unverified" : "not_required", empty.Status);
                        using var detail = JsonDocument.Parse(success.DetailJson);
                        var seen = detail.RootElement.GetProperty("passed").EnumerateArray()
                            .Select(x => x.GetString())
                            .ToHashSet();
                        Assert.Equal(gps, seen.Contains("gps"));
                        Assert.Equal(nfc, seen.Contains("nfc"));
                        Assert.Equal(qr, seen.Contains("qr"));
                    }
                }
            }
        }
    }

    [Fact]
    public void AnyAcceptsOneSuccessWhileAllNamesMissingEvidenceAndKeepsBestStrength()
    {
        RouteStore store = Store(35.7m, 51.4m, "TAG", "QR");
        var evidence = new VisitEvidence(35.72m, 51.4m, "TAG", true, null);
        VisitVerificationResult any = VisitVerificationEngine.Evaluate(
            FieldSalesFactory.Policy(gps: true, nfc: true, qr: true, mode: VerificationMode.Any),
            store,
            evidence);
        Assert.True(any.Verified);
        Assert.Equal("nfc_crypto", any.Strength);
        AssertDetail(any, "failed", "gps");
        AssertDetail(any, "unavailable", "qr");
        VisitVerificationResult all = VisitVerificationEngine.Evaluate(
            FieldSalesFactory.Policy(gps: true, nfc: true, qr: true, mode: VerificationMode.All),
            store,
            evidence);
        Assert.False(all.Verified);
        Assert.Equal("nfc_crypto", all.Strength);
        Assert.Contains("qr", all.DetailJson, StringComparison.Ordinal);
    }

    [Fact]
    public void DetailSerializationExplainsEveryFailureWithoutDeviceInput()
    {
        VisitVerificationResult result = VisitVerificationEngine.Evaluate(
            FieldSalesFactory.Policy(gps: true, nfc: true, qr: true, mode: VerificationMode.Any),
            Store(35.7m, 51.4m, "TAG", "QR"),
            new VisitEvidence(null, null, "OTHER", null, "OTHER"));
        using var detail = JsonDocument.Parse(result.DetailJson);
        Assert.Equal(8, detail.RootElement.EnumerateObject().Count());
        Assert.True(detail.RootElement.GetProperty("reasons").GetArrayLength() >= 3);
    }

    private static VisitVerificationResult EvaluateGps(decimal lat1, decimal lng1, decimal lat2, decimal lng2, int radius) =>
        VisitVerificationEngine.Evaluate(
            FieldSalesFactory.Policy(name: "gps", gps: true, distance: radius, nfc: false, qr: false),
            Store(lat2, lng2, "", ""),
            new VisitEvidence(lat1, lng1, null, null, null));

    private static RouteStore Store(decimal? lat, decimal? lng, string nfc, string qr) =>
        FieldSalesFactory.Stop(latitude: lat, longitude: lng, nfcTagUid: nfc, qrCode: qr);

    private static void AssertDetail(VisitVerificationResult result, string collection, string value)
    {
        using var json = JsonDocument.Parse(result.DetailJson);
        Assert.Contains(json.RootElement.GetProperty(collection).EnumerateArray(), x => x.GetString() == value);
    }
}
