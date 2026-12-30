using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

public static class BusinessIdempotencyFingerprint
{
    public const int MaxLength = 64;

    // Existing untagged JSON/SHA-256 representation, retained for Customers and existing callers.
    public static string Compute(params object?[] values) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(values)));

    // Explicit, compact version tag fits the existing 64-character fingerprint columns.
    public static string ComputeVersion2(params object?[] values) =>
        "v2:" + Convert.ToBase64String(Convert.FromHexString(Compute(values)));

    public static bool IsVersion2(string? fingerprint) => fingerprint is { Length: 47 }
        && fingerprint.StartsWith("v2:", StringComparison.Ordinal)
        && Convert.TryFromBase64String(fingerprint[3..], new byte[32], out int bytesWritten) && bytesWritten == 32;

    public static bool IsPreviousDigest(string? fingerprint) =>
        fingerprint is { Length: MaxLength } && fingerprint.All(Uri.IsHexDigit) || IsVersion2(fingerprint);

    // Existing Customers JSON digests used the same algorithm with an untagged hex representation.
    public static VersionedBusinessFingerprint UpgradeUntaggedJson(params object?[] values)
    {
        string previous = Compute(values);
        return new("v2:" + Convert.ToBase64String(Convert.FromHexString(previous)), previous);
    }

    public static VersionedBusinessFingerprint UpgradeDelimitedV1(bool upperCase, params object?[] values) =>
        UpgradeDelimitedV1(upperCase, values, values);

    // Canonical inputs may be structured instead of the historical joined-string representation.
    public static VersionedBusinessFingerprint UpgradeDelimitedV1(bool upperCase, object?[] currentValues, object?[] legacyValues) =>
        new(ComputeVersion2([.. currentValues.Select(Normalize)]), ComputeLegacyDelimitedV1(upperCase, null, legacyValues));

    // Compatibility only: the exact old culture, trimming, delimiter and casing must be preserved.
    public static string ComputeLegacyDelimitedV1(bool upperCase, CultureInfo? culture, params object?[] values)
    {
        string payload = string.Join('|', values.Select(value =>
            (culture is not null && value is IFormattable formattable
                ? formattable.ToString(null, culture) : value?.ToString())?.Trim() ?? string.Empty));
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return upperCase ? Convert.ToHexString(hash) : Convert.ToHexStringLower(hash);
    }

    public static object? NormalizePreservingNull(object? value) => value switch
    {
        string text => text.Trim(),
        decimal amount => decimal.Parse(amount.ToString("G29", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture),
        _ => value
    };

    private static object? Normalize(object? value) => value switch
    {
        null => string.Empty,
        object?[] items => items.Select(Normalize).ToArray(),
        _ => NormalizePreservingNull(value)
    };
}
