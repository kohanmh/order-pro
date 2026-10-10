using System.Security.Cryptography;
using System.Text;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.Modules.Catalog.Domain.Receipts;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

internal static class IdempotencyFingerprint
{
    public static string Compute(params object?[] values) =>
        Convert.ToHexStringLower(SHA256.HashData(
            Encoding.UTF8.GetBytes(string.Join('|', values.Select(x => x?.ToString()?.Trim() ?? string.Empty)))));
}

internal sealed record IdempotencyDecision(bool ShouldReplay, Guid ResourceId, Error? Error)
{
    public static IdempotencyDecision Proceed() => new(false, Guid.Empty, null);

    public static IdempotencyDecision Replay(Guid resourceId) => new(true, resourceId, null);

    public static IdempotencyDecision Fail(Error error) => new(false, Guid.Empty, error);
}

internal static class IdempotencyGuard
{
    public static async Task<IdempotencyDecision> EvaluateAsync(
        ICatalogMutationReceiptRepository receipts,
        string key,
        string fingerprint,
        CancellationToken cancellationToken)
    {
        string normalized = key.Trim();
        if (normalized.Length is 0 or > 160)
        {
            return IdempotencyDecision.Fail(CatalogErrors.IdempotencyKeyRequired);
        }

        CatalogMutationReceipt? existing = await receipts.GetByKeyAsync(normalized, cancellationToken);
        if (existing is null)
        {
            return IdempotencyDecision.Proceed();
        }

        return existing.Fingerprint == fingerprint
            ? IdempotencyDecision.Replay(existing.ResourceId)
            : IdempotencyDecision.Fail(CatalogErrors.IdempotencyConflict);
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
        if (string.IsNullOrWhiteSpace(rowVersion))
        {
            return Result.Failure<byte[]>(invalid);
        }

        string value = rowVersion.Trim().Trim('"');
        if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return TryParseHex(value[2..], invalid);
        }

        value = value.Replace('-', '+').Replace('_', '/').Replace(' ', '+');
        switch (value.Length % 4)
        {
            case 1:
                return Result.Failure<byte[]>(invalid);
            case 2:
                value += "==";
                break;
            case 3:
                value += "=";
                break;
        }

        try
        {
            byte[] bytes = Convert.FromBase64String(value);
            return bytes.Length == 8
                ? bytes
                : Result.Failure<byte[]>(invalid);
        }
        catch (FormatException)
        {
            return Result.Failure<byte[]>(invalid);
        }
    }

    public static byte[] AlignWithLoaded(byte[] loaded, byte[] client)
    {
        if (loaded.Length == 0)
        {
            return client;
        }

        if (loaded.AsSpan().SequenceEqual(client))
        {
            return loaded;
        }

        if (loaded.Length != client.Length)
        {
            return client;
        }

        byte[] reversed = new byte[client.Length];
        for (int i = 0; i < client.Length; i++)
        {
            reversed[i] = client[client.Length - 1 - i];
        }

        return loaded.AsSpan().SequenceEqual(reversed) ? loaded : client;
    }

    private static Result<byte[]> TryParseHex(string hex, Error invalid)
    {
        if (hex.Length != 16)
        {
            return Result.Failure<byte[]>(invalid);
        }

        try
        {
            return Convert.FromHexString(hex);
        }
        catch (FormatException)
        {
            return Result.Failure<byte[]>(invalid);
        }
    }
}

internal static class CatalogPaging
{
    public static (int Page, int PageSize, string Term) Normalize(int page, int pageSize, string? searchTerm, int defaultPageSize = 10)
    {
        int normalizedPage = page < 1 ? 1 : page;
        int normalizedSize = pageSize < 1 ? defaultPageSize : pageSize;
        if (normalizedSize > 100)
        {
            normalizedSize = 100;
        }

        string term = (searchTerm ?? string.Empty).Trim();
        if (term.Length > 100)
        {
            term = term[..100];
        }

        return (normalizedPage, normalizedSize, term);
    }
}
