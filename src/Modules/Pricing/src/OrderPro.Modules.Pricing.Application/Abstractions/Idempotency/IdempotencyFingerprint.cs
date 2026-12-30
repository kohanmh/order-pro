using OrderPro.BuildingBlocks.Application.Idempotency;
using System.Security.Cryptography;
using System.Text;

namespace OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

internal static class IdempotencyFingerprint
{
    public static string Compute(params object?[] values) =>
        Convert.ToHexStringLower(SHA256.HashData(
            Encoding.UTF8.GetBytes(string.Join('|', values.Select(x => x?.ToString()?.Trim() ?? string.Empty)))));
}

internal static class PricingIdempotency
{
    internal static Result<BusinessIdempotencyRequest> CreateRequest(string key, string fingerprint)
    {
        string normalized = key.Trim();
        if (normalized.Length is 0 or > 160)
        {
            return Result.Failure<BusinessIdempotencyRequest>(PricingErrors.IdempotencyKeyRequired);
        }

        // Preserve the existing module-wide key and historical SHA-256 fingerprint.
        return Result.Success(new BusinessIdempotencyRequest(
            new IdempotencyIdentity("pricing-mutation", "global", normalized), fingerprint));
    }
}
internal static class IdentifierNormalizer
{
    public static Guid[] Normalize(IReadOnlyList<Guid>? ids) =>
        (ids ?? []).Where(x => x != Guid.Empty).Distinct().OrderBy(x => x).ToArray();

    public static Guid[] DistinctPreserve(IReadOnlyList<Guid>? ids) =>
        (ids ?? []).Where(x => x != Guid.Empty).Distinct().ToArray();
}

internal static class RowVersionParser
{
    public static Result<byte[]> Parse(string rowVersion, Error invalid)
    {
        try
        {
            return Convert.FromBase64String(rowVersion);
        }
        catch (FormatException)
        {
            return Result.Failure<byte[]>(invalid);
        }
    }
}
