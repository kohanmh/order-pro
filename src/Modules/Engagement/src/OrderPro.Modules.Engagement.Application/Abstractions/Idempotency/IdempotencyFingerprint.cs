using System.Security.Cryptography;
using System.Text;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Campaigns;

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

internal static class PricingPaging
{
    public static (int Page, int PageSize, string Term) Normalize(
        int page,
        int pageSize,
        string? searchTerm,
        int defaultPageSize = 10)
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
