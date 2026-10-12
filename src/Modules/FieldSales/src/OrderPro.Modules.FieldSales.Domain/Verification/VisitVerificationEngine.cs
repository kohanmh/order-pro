using System.Text.Json;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Domain.Verification;

public sealed record VisitEvidence(
    decimal? Latitude,
    decimal? Longitude,
    string? NfcTagUid,
    bool? NfcSignatureValid,
    string? QrCode);

public sealed record VisitVerificationResult(
    bool Verified,
    string Status,
    string Strength,
    int? DistanceMeters,
    string DetailJson)
{
    public IReadOnlyList<string> Passed { get; init; } = [];
    public IReadOnlyList<string> Failed { get; init; } = [];
    public IReadOnlyList<string> Unavailable { get; init; } = [];
    public IReadOnlyList<string> Reasons { get; init; } = [];
}

public static class VisitVerificationEngine
{
    private static readonly string[] MethodNames = ["gps", "nfc", "qr"];

    public static IReadOnlyDictionary<string, int> StrengthRanks { get; } = new Dictionary<string, int>
    {
        ["none"] = 0,
        ["gps"] = 1,
        ["qr"] = 2,
        ["nfc_plain"] = 3,
        ["nfc_crypto"] = 4
    };

    public static VisitVerificationResult Evaluate(
        VisitVerificationPolicy policy,
        RouteStore store,
        VisitEvidence evidence)
    {
        var passed = new List<string>();
        var failed = new List<string>();
        var unavailable = new List<string>();
        var reasons = new List<string>();
        double? distance = null;

        EvaluateGps(policy, store, evidence, passed, failed, unavailable, reasons, ref distance);
        EvaluateNfc(policy, store, evidence, passed, failed, unavailable, reasons);
        EvaluateQr(policy, store, evidence, passed, failed, unavailable, reasons);

        int enabled = (policy.GpsEnabled ? 1 : 0) + (policy.NfcEnabled ? 1 : 0) + (policy.QrEnabled ? 1 : 0);
        bool verified = IsVerified(policy, enabled, passed.Count);
        string status = ResolveStatus(enabled, verified);
        AddSummaryReason(policy, enabled, verified, passed, reasons);

        string[] strengths = passed.Select(method => StrengthName(method, evidence)).ToArray();
        string strength = strengths.OrderByDescending(x => StrengthRanks[x]).FirstOrDefault() ?? "none";
        int? rounded = distance.HasValue ? (int?)Math.Round(distance.Value, MidpointRounding.AwayFromZero) : null;
        string detail = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["verified"] = verified,
            ["result"] = status,
            ["strength"] = strength,
            ["passed"] = passed,
            ["failed"] = failed,
            ["unavailable"] = unavailable,
            ["distance_m"] = distance.HasValue ? Math.Round(distance.Value, 1) : null,
            ["reasons"] = reasons
        });

        return new VisitVerificationResult(verified, status, strength, rounded, detail)
        {
            Passed = passed,
            Failed = failed,
            Unavailable = unavailable,
            Reasons = reasons
        };
    }

    public static double HaversineMetres(double lat1, double lon1, double lat2, double lon2)
    {
        const double radius = 6371000;
        double p1 = lat1 * Math.PI / 180;
        double p2 = lat2 * Math.PI / 180;
        double dp = (lat2 - lat1) * Math.PI / 180;
        double dl = (lon2 - lon1) * Math.PI / 180;
        double a = Math.Sin(dp / 2) * Math.Sin(dp / 2)
            + Math.Cos(p1) * Math.Cos(p2) * Math.Sin(dl / 2) * Math.Sin(dl / 2);
        return 2 * radius * Math.Asin(Math.Sqrt(a));
    }

    private static void EvaluateGps(
        VisitVerificationPolicy policy,
        RouteStore store,
        VisitEvidence evidence,
        List<string> passed,
        List<string> failed,
        List<string> unavailable,
        List<string> reasons,
        ref double? distance)
    {
        if (!policy.GpsEnabled)
        {
            return;
        }

        if (!Valid(evidence.Latitude, evidence.Longitude))
        {
            unavailable.Add("gps");
            reasons.Add("موقعیت دستگاه در دسترس نبود");
            return;
        }

        if (!Valid(store.Latitude, store.Longitude))
        {
            unavailable.Add("gps");
            reasons.Add("مختصات فروشگاه ثبت نشده است");
            return;
        }

        distance = HaversineMetres(
            (double)evidence.Latitude!.Value,
            (double)evidence.Longitude!.Value,
            (double)store.Latitude!.Value,
            (double)store.Longitude!.Value);
        if (distance <= policy.GpsMaxDistanceMeters)
        {
            passed.Add("gps");
            return;
        }

        failed.Add("gps");
        reasons.Add($"فاصله {Math.Round(distance.Value, 1)} متر، بیش از حد مجاز {policy.GpsMaxDistanceMeters} متر");
    }

    private static void EvaluateNfc(
        VisitVerificationPolicy policy,
        RouteStore store,
        VisitEvidence evidence,
        List<string> passed,
        List<string> failed,
        List<string> unavailable,
        List<string> reasons)
    {
        if (!policy.NfcEnabled)
        {
            return;
        }

        string value = (evidence.NfcTagUid ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            unavailable.Add("nfc");
            reasons.Add("تگ NFC خوانده نشد");
            return;
        }

        if (store.NfcTagUid.Length > 0 && !StringComparer.Ordinal.Equals(value, store.NfcTagUid))
        {
            failed.Add("nfc");
            reasons.Add("تگ NFC متعلق به این فروشگاه نیست");
            return;
        }

        // null = plain tag (no crypto); false = crypto signature failed; true = crypto ok.
        if (evidence.NfcSignatureValid == false)
        {
            failed.Add("nfc");
            reasons.Add("امضای تگ NFC معتبر نیست");
            return;
        }

        passed.Add("nfc");
    }

    private static void EvaluateQr(
        VisitVerificationPolicy policy,
        RouteStore store,
        VisitEvidence evidence,
        List<string> passed,
        List<string> failed,
        List<string> unavailable,
        List<string> reasons)
    {
        if (!policy.QrEnabled)
        {
            return;
        }

        string value = (evidence.QrCode ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            unavailable.Add("qr");
            reasons.Add("کد QR اسکن نشد");
            return;
        }

        if (store.QrCode.Length > 0 && !StringComparer.Ordinal.Equals(value, store.QrCode))
        {
            failed.Add("qr");
            reasons.Add("کد QR متعلق به این فروشگاه نیست");
            return;
        }

        passed.Add("qr");
    }

    private static bool IsVerified(VisitVerificationPolicy policy, int enabled, int passedCount)
    {
        if (enabled == 0)
        {
            return true;
        }

        if (policy.Mode == VerificationMode.All)
        {
            return passedCount == enabled;
        }

        return passedCount > 0;
    }

    private static string ResolveStatus(int enabled, bool verified)
    {
        if (enabled == 0)
        {
            return "not_required";
        }

        return verified ? "verified" : "unverified";
    }

    private static void AddSummaryReason(
        VisitVerificationPolicy policy,
        int enabled,
        bool verified,
        List<string> passed,
        List<string> reasons)
    {
        if (enabled == 0)
        {
            reasons.Add("هیچ روش تأییدی فعال نیست");
            return;
        }

        if (verified)
        {
            return;
        }

        if (policy.Mode != VerificationMode.All)
        {
            reasons.Add("هیچ\u200Cکدام از روش\u200Cهای فعال موفق نشد");
            return;
        }

        IEnumerable<string> missing = MethodNames.Where(x =>
            (x == "gps" && policy.GpsEnabled || x == "nfc" && policy.NfcEnabled || x == "qr" && policy.QrEnabled)
            && !passed.Contains(x));
        reasons.Add($"حالت سخت\u200Cگیرانه: همهٔ روش\u200Cهای فعال باید موفق شوند ({string.Join(", ", missing)} نشد)");
    }

    private static string StrengthName(string method, VisitEvidence evidence)
    {
        if (method != "nfc")
        {
            return method;
        }

        // null signature => plain; only explicit true is crypto.
        return evidence.NfcSignatureValid == true ? "nfc_crypto" : "nfc_plain";
    }

    private static bool Valid(decimal? lat, decimal? lng) =>
        lat is >= -90 and <= 90 && lng is >= -180 and <= 180;
}
