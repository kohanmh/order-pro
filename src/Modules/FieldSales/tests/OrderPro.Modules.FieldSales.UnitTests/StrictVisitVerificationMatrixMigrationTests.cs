using System.Text.Json;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class StrictVisitVerificationMatrixMigrationTests
{
    [Fact]
    public void ZeroDistance() =>
        Assert.Equal(0, VisitVerificationEngine.HaversineMetres(35.7, 51.4, 35.7, 51.4), 6);

    [Fact]
    public void KnownSeparation() =>
        Assert.InRange(VisitVerificationEngine.HaversineMetres(35.7, 51.4, 35.7001, 51.4), 10.8, 11.4);

    [Fact]
    public void DistanceIsSymmetric() =>
        Assert.Equal(
            VisitVerificationEngine.HaversineMetres(35.7, 51.4, 35.72, 51.43),
            VisitVerificationEngine.HaversineMetres(35.72, 51.43, 35.7, 51.4),
            6);

    [Fact]
    public void DisabledMethodsYieldNotRequired()
    {
        VisitVerificationResult result = Eval(false, false, false);
        Assert.True(result.Verified);
        Assert.Equal("not_required", result.Status);
        Assert.Equal("none", result.Strength);
    }

    [Fact]
    public void DisabledMethodsYieldNotRequiredInAllMode() =>
        Assert.Equal("not_required", Eval(false, false, false, VerificationMode.All).Status);

    [Fact]
    public void InsideGpsRadiusPasses()
    {
        VisitVerificationResult result = Eval(evidence: Door());
        Assert.True(result.Verified);
        Assert.Equal("gps", result.Strength);
        Assert.True(result.DistanceMeters < 150);
    }

    [Fact]
    public void OutsideGpsRadiusFails()
    {
        VisitVerificationResult result = Eval(evidence: Far());
        Assert.False(result.Verified);
        Assert.Contains("gps", Items(result, "failed"));
        Assert.DoesNotContain("gps", Items(result, "unavailable"));
    }

    [Fact]
    public void FailedGpsRetainsDistance() => Assert.True(Eval(evidence: Far()).DistanceMeters > 2000);

    [Fact]
    public void GpsRadiusBoundaryIsInclusive()
    {
        double measured = VisitVerificationEngine.HaversineMetres(35.72, 51.4, 35.7, 51.4);
        Assert.True(Eval(distance: (int)Math.Ceiling(measured), evidence: Far()).Verified);
        Assert.False(Eval(distance: (int)Math.Floor(measured) - 1, evidence: Far()).Verified);
    }

    [Fact]
    public void MissingDeviceGpsIsUnavailable()
    {
        VisitVerificationResult result = Eval();
        Assert.Contains("gps", Items(result, "unavailable"));
        Assert.Empty(Items(result, "failed"));
    }

    [Fact]
    public void MissingStoreGpsIsUnavailable()
    {
        VisitVerificationResult result = Eval(evidence: Door(), storeCoordinates: false);
        Assert.Contains("gps", Items(result, "unavailable"));
        Assert.Empty(Items(result, "failed"));
        Assert.Null(result.DistanceMeters);
    }

    [Fact]
    public void PlainNfcPassesWithLowerStrength()
    {
        VisitVerificationResult result = Eval(false, true, false, evidence: Evidence(nfc: "TAG-042"));
        Assert.True(result.Verified);
        Assert.Equal("nfc_plain", result.Strength);
    }

    [Fact]
    public void SignedNfcIsStrongest()
    {
        VisitVerificationResult result = Eval(false, true, false, evidence: Evidence(nfc: "TAG-042", signature: true));
        Assert.Equal("nfc_crypto", result.Strength);
        Assert.Equal(4, VisitVerificationEngine.StrengthRanks.Values.Max());
    }

    [Fact]
    public void BadNfcSignatureFails()
    {
        VisitVerificationResult result = Eval(false, true, false, evidence: Evidence(nfc: "TAG-042", signature: false));
        Assert.False(result.Verified);
        Assert.Contains("nfc", Items(result, "failed"));
    }

    [Fact]
    public void ForeignNfcTagFails()
    {
        VisitVerificationResult result = Eval(false, true, false, evidence: Evidence(nfc: "TAG-999"));
        Assert.False(result.Verified);
        Assert.Contains("nfc", Items(result, "failed"));
    }

    [Fact]
    public void MissingNfcIsUnavailable()
    {
        VisitVerificationResult result = Eval(false, true, false);
        Assert.Contains("nfc", Items(result, "unavailable"));
        Assert.Empty(Items(result, "failed"));
    }

    [Fact]
    public void UnregisteredShopAcceptsAnyNfc() =>
        Assert.True(Eval(false, true, false, evidence: Evidence(nfc: "WHATEVER"), registeredNfc: false).Verified);

    [Fact]
    public void CorrectQrPasses()
    {
        VisitVerificationResult result = Eval(false, false, true, evidence: Evidence(qr: "QR-042"));
        Assert.True(result.Verified);
        Assert.Equal("qr", result.Strength);
    }

    [Fact]
    public void ForeignQrFails()
    {
        VisitVerificationResult result = Eval(false, false, true, evidence: Evidence(qr: "QR-999"));
        Assert.False(result.Verified);
        Assert.Contains("qr", Items(result, "failed"));
    }

    [Fact]
    public void MissingQrIsUnavailable()
    {
        VisitVerificationResult result = Eval(false, false, true);
        Assert.Contains("qr", Items(result, "unavailable"));
        Assert.Empty(Items(result, "failed"));
    }

    [Fact]
    public void QrStrengthBetweenGpsAndNfc()
    {
        Assert.True(VisitVerificationEngine.StrengthRanks["gps"] < VisitVerificationEngine.StrengthRanks["qr"]);
        Assert.True(VisitVerificationEngine.StrengthRanks["qr"] < VisitVerificationEngine.StrengthRanks["nfc_plain"]);
    }

    [Fact]
    public void QrAloneCarriesAnyMode()
    {
        VisitVerificationResult result = Eval(true, true, true, evidence: Evidence(qr: "QR-042"));
        Assert.True(result.Verified);
        Assert.Equal(["qr"], Items(result, "passed"));
        Assert.Equal(new HashSet<string> { "gps", "nfc" }, Items(result, "unavailable").ToHashSet());
    }

    [Fact]
    public void StrongestSuccessfulMethodReported() =>
        Assert.Equal(
            "nfc_crypto",
            Eval(true, true, true, evidence: Evidence(35.7001m, 51.4001m, "TAG-042", true, "QR-042")).Strength);

    [Fact]
    public void AnyModeSurvivesOneFailure()
    {
        VisitVerificationResult result = Eval(true, true, true, evidence: Evidence(35.72m, 51.4m, "TAG-042"));
        Assert.True(result.Verified);
        Assert.Contains("gps", Items(result, "failed"));
        Assert.Contains("nfc", Items(result, "passed"));
    }

    [Fact]
    public void AllUnavailableIsUnverified()
    {
        VisitVerificationResult result = Eval(true, true, true);
        Assert.False(result.Verified);
        Assert.Equal("unverified", result.Status);
        Assert.Equal("none", result.Strength);
    }

    [Fact]
    public void AllModeAcceptsAllThree()
    {
        VisitVerificationResult result = Eval(
            true,
            true,
            true,
            VerificationMode.All,
            evidence: Evidence(35.7001m, 51.4001m, "TAG-042", true, "QR-042"));
        Assert.True(result.Verified);
        Assert.Equal(new HashSet<string> { "gps", "nfc", "qr" }, Items(result, "passed").ToHashSet());
    }

    [Fact]
    public void AllModeRejectsUnavailableSignal()
    {
        VisitVerificationResult result = Eval(
            true,
            true,
            true,
            VerificationMode.All,
            evidence: Evidence(35.7001m, 51.4001m, "TAG-042"));
        Assert.False(result.Verified);
        Assert.Contains("qr", Items(result, "unavailable"));
    }

    [Fact]
    public void AllModeReasonNamesMissingSignal() =>
        Assert.Contains(
            "qr",
            string.Join(' ', Reasons(Eval(true, true, true, VerificationMode.All, evidence: Evidence(35.7001m, 51.4001m, "TAG-042")))),
            StringComparison.Ordinal);

    [Fact]
    public void FailedAllModeRetainsBestStrength() =>
        Assert.Equal(
            "nfc_crypto",
            Eval(true, true, true, VerificationMode.All, evidence: Evidence(nfc: "TAG-042", signature: true)).Strength);

    [Fact]
    public void SingleMethodAllEqualsAny()
    {
        VisitEvidence evidence = Evidence(qr: "QR-042");
        Assert.Equal(
            Eval(false, false, true, VerificationMode.Any, evidence: evidence).Verified,
            Eval(false, false, true, VerificationMode.All, evidence: evidence).Verified);
    }

    [Fact]
    public void PerfectEvidenceAcceptedAcrossMatrix()
    {
        foreach ((bool gps, bool nfc, bool qr, VerificationMode mode) in MatrixModes())
        {
            VisitVerificationResult result = Eval(gps, nfc, qr, mode, evidence: Evidence(35.7001m, 51.4001m, "TAG-042", true, "QR-042"));
            Assert.True(result.Verified);
            Assert.Equal(gps || nfc || qr ? "verified" : "not_required", result.Status);
        }
    }

    [Fact]
    public void EmptyEvidenceRejectedWheneverEnabled()
    {
        foreach ((bool gps, bool nfc, bool qr, VerificationMode mode) in MatrixModes())
        {
            VisitVerificationResult result = Eval(gps, nfc, qr, mode);
            if (gps || nfc || qr)
            {
                Assert.False(result.Verified);
                Assert.Equal("unverified", result.Status);
            }
            else
            {
                Assert.Equal("not_required", result.Status);
            }
        }
    }

    [Fact]
    public void DisabledMethodsAbsentFromRecord()
    {
        foreach ((bool gps, bool nfc, bool qr, VerificationMode _) in MatrixModes().Where(x => x.Mode == VerificationMode.Any))
        {
            VisitVerificationResult result = Eval(gps, nfc, qr, evidence: Evidence(35.7001m, 51.4001m, "TAG-042", true, "QR-042"));
            var seen = Items(result, "passed")
                .Concat(Items(result, "failed"))
                .Concat(Items(result, "unavailable"))
                .ToHashSet();
            Assert.Equal(gps, seen.Contains("gps"));
            Assert.Equal(nfc, seen.Contains("nfc"));
            Assert.Equal(qr, seen.Contains("qr"));
        }
    }

    [Fact]
    public void StrictNeverMorePermissiveThanAny()
    {
        VisitEvidence[] cases =
        [
            Evidence(35.7001m, 51.4001m, "TAG-042", true, "QR-042"),
            Door(),
            Evidence(qr: "QR-042"),
            Evidence(35.72m, 51.4m, "TAG-042"),
            Evidence()
        ];
        foreach ((bool gps, bool nfc, bool qr, VerificationMode _) in MatrixModes().Where(x => x.Mode == VerificationMode.Any))
        {
            foreach (VisitEvidence evidence in cases)
            {
                if (Eval(gps, nfc, qr, VerificationMode.All, evidence: evidence).Verified)
                {
                    Assert.True(Eval(gps, nfc, qr, VerificationMode.Any, evidence: evidence).Verified);
                }
            }
        }
    }

    [Fact]
    public void OutcomeDictionaryIsJsonSafeAndExact()
    {
        VisitVerificationResult result = Eval(true, true, true, evidence: Far());
        using var json = JsonDocument.Parse(result.DetailJson);
        Assert.Equal(
            new HashSet<string> { "verified", "result", "strength", "passed", "failed", "unavailable", "distance_m", "reasons" },
            json.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet());
    }

    [Fact]
    public void ReasonsExplainEachFailure() =>
        Assert.True(Reasons(Eval(true, true, true, evidence: Far())).Length >= 3);

    private static VisitVerificationResult Eval(
        bool gps = true,
        bool nfc = false,
        bool qr = false,
        VerificationMode mode = VerificationMode.Any,
        int distance = 150,
        VisitEvidence? evidence = null,
        bool storeCoordinates = true,
        bool registeredNfc = true)
    {
        VisitVerificationPolicy policy = FieldSalesFactory.Policy("p", gps, distance, nfc, qr, mode);
        RouteStore stop = FieldSalesFactory.Stop(
            latitude: storeCoordinates ? 35.7m : null,
            longitude: storeCoordinates ? 51.4m : null,
            nfcTagUid: registeredNfc ? "TAG-042" : null,
            qrCode: "QR-042");
        return VisitVerificationEngine.Evaluate(policy, stop, evidence ?? Evidence());
    }

    private static VisitEvidence Evidence(
        decimal? lat = null,
        decimal? lng = null,
        string? nfc = null,
        bool? signature = null,
        string? qr = null) =>
        new(lat, lng, nfc, signature, qr);

    private static VisitEvidence Door() => Evidence(35.7001m, 51.4001m);

    private static VisitEvidence Far() => Evidence(35.72m, 51.4m);

    private static string[] Items(VisitVerificationResult result, string key)
    {
        using var json = JsonDocument.Parse(result.DetailJson);
        return json.RootElement.GetProperty(key).EnumerateArray().Select(v => v.GetString()!).ToArray();
    }

    private static string[] Reasons(VisitVerificationResult result) => Items(result, "reasons");

    private static IEnumerable<(bool Gps, bool Nfc, bool Qr, VerificationMode Mode)> MatrixModes()
    {
        foreach (bool gps in new[] { true, false })
        {
            foreach (bool nfc in new[] { true, false })
            {
                foreach (bool qr in new[] { true, false })
                {
                    foreach (VerificationMode mode in new[] { VerificationMode.Any, VerificationMode.All })
                    {
                        yield return (gps, nfc, qr, mode);
                    }
                }
            }
        }
    }
}
