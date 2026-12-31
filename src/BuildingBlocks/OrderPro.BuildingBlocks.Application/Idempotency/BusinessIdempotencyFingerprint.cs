using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

public static class BusinessIdempotencyFingerprint
{
    // Physical storage capacity is independent of the wire representation lengths.
    public const int MaxLength = IdempotencyFingerprintCapacity.MaxLength;
    private const int LegacyHexLength = SHA256.HashSizeInBytes * 2;
    private const int CurrentVersion = 2;
    private const int CurrentEncodedLength = ((SHA256.HashSizeInBytes + 2) / 3) * 4;
    private static readonly string CurrentPrefix = "v" + CurrentVersion.ToString(CultureInfo.InvariantCulture) + ":";

    private static byte[] ComputeJsonDigest(object?[] values) =>
        SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(values));

    private static string FormatCurrent(byte[] digest) => CurrentPrefix + Convert.ToBase64String(digest);

    private static string FormatHex(byte[] digest, bool upperCase = false) =>
        upperCase ? Convert.ToHexString(digest) : Convert.ToHexStringLower(digest);

    // Existing untagged JSON/SHA-256 representation, retained for Customers and existing callers.
    public static string Compute(params object?[] values) => FormatHex(ComputeJsonDigest(values));

    public static string ComputeVersion2(params object?[] values) => FormatCurrent(ComputeJsonDigest(values));

    // Some legacy ledgers serialized a single JSON value rather than an array of fields.
    public static VersionedBusinessFingerprint UpgradeJsonValue(object value)
    {
        byte[] digest = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value));
        return new(FormatCurrent(digest), FormatHex(digest));
    }

    public static string ComputeLegacyJsonValue(object value, bool upperCase) =>
        FormatHex(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)), upperCase);

    /// <summary>Upgrades an already-computed historical digest without rehashing or changing its exact casing.</summary>
    public static VersionedBusinessFingerprint UpgradeLegacyDigest(string digest)
    {
        if (!IsLegacyHexDigest(digest))
        {
            throw new ArgumentException("Expected a complete previous SHA-256 digest.", nameof(digest));
        }
        return new(FormatCurrent(Convert.FromHexString(digest)), digest);
    }

    public static bool IsVersion2(string? fingerprint)
    {
        if (fingerprint is null || fingerprint.Length != CurrentPrefix.Length + CurrentEncodedLength
            || !fingerprint.StartsWith(CurrentPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        Span<byte> digest = stackalloc byte[SHA256.HashSizeInBytes];
        return Convert.TryFromBase64Chars(fingerprint.AsSpan(CurrentPrefix.Length), digest, out int bytesWritten)
            && bytesWritten == SHA256.HashSizeInBytes;
    }

    public static bool IsPreviousDigest(string? fingerprint) =>
        IsLegacyHexDigest(fingerprint) || IsVersion2(fingerprint);

    internal static bool IsLegacyHexDigest(string? fingerprint) =>
        fingerprint is { Length: LegacyHexLength } && fingerprint.All(Uri.IsHexDigit);

    // Existing Customers JSON digests used the same algorithm with an untagged hex representation.
    public static VersionedBusinessFingerprint UpgradeUntaggedJson(params object?[] values)
    {
        byte[] digest = ComputeJsonDigest(values);
        return new(FormatCurrent(digest), FormatHex(digest));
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
        return FormatHex(hash, upperCase);
    }

    // Matching is exact, not structural equivalence. Callers must supply only
    // candidates approved for the particular identity or business evidence.
    public static bool MatchesExact(string? persisted, string? candidate) =>
        string.Equals(persisted, candidate, StringComparison.Ordinal);

    public static bool MatchesAny(string? persisted, IReadOnlyList<string>? approved)
    {
        if (approved is null)
        {
            return false;
        }

        for (int i = 0; i < approved.Count; i++)
        {
            if (MatchesExact(persisted, approved[i]))
            {
                return true;
            }
        }

        return false;
    }

    public static bool MatchesApproved(string? persisted, string? current, IReadOnlyList<string>? compatible = null) =>
        MatchesExact(persisted, current) || MatchesAny(persisted, compatible);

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
