using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using System.Security.Cryptography;
using System.Text;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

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
        ICampaignMutationReceiptRepository receipts,
        string key,
        string fingerprint,
        CancellationToken cancellationToken)
    {
        string normalized = key.Trim();
        if (normalized.Length is 0 or > 160)
        {
            return IdempotencyDecision.Fail(EngagementErrors.IdempotencyKeyRequired);
        }

        CampaignMutationReceipt? existing = await receipts.GetByKeyAsync(normalized, cancellationToken);
        if (existing is null)
        {
            return IdempotencyDecision.Proceed();
        }

        return existing.RequestFingerprint == fingerprint
            ? IdempotencyDecision.Replay(existing.ResourceId)
            : IdempotencyDecision.Fail(EngagementErrors.IdempotencyConflict);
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
            try
            {
                return Convert.FromHexString(value[2..]);
            }
            catch (FormatException)
            {
                return Result.Failure<byte[]>(invalid);
            }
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

    public static bool MatchesLoaded(byte[] loaded, byte[] client) =>
        loaded.AsSpan().SequenceEqual(AlignWithLoaded(loaded, client));
}
