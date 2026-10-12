using System.Security.Cryptography;
using System.Text;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Documents;

namespace OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;

internal static class IdempotencyFingerprint
{
    public static string Compute(params object?[] values) =>
        Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes(string.Join('|', values.Select(x => x?.ToString()?.Trim() ?? string.Empty)))));

    public static string Canonical(params object?[] values) =>
        Compute(["v1", .. values]);
}

internal sealed record IdempotencyDecision(bool ShouldReplay, Guid ResourceId, Error? Error)
{
    public static IdempotencyDecision Proceed() => new(false, Guid.Empty, null);

    public static IdempotencyDecision Replay(Guid resourceId) => new(true, resourceId, null);

    public static IdempotencyDecision Fail(Error error) => new(false, Guid.Empty, error);
}

internal static class InventoryOperationGuard
{
    public static async Task<IdempotencyDecision> EvaluateAsync(
        IInventoryOperationRepository operations,
        string operation,
        string key,
        string fingerprint,
        CancellationToken cancellationToken)
    {
        string normalized = (key ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 160)
        {
            return IdempotencyDecision.Fail(InventoryErrors.IdempotencyKeyRequired);
        }

        InventoryOperation? existing = await operations.GetAsync(operation, normalized, cancellationToken);
        if (existing is null)
        {
            return IdempotencyDecision.Proceed();
        }

        return existing.RequestFingerprint == fingerprint
            ? IdempotencyDecision.Replay(existing.ResourceId)
            : IdempotencyDecision.Fail(InventoryErrors.IdempotencyConflict);
    }
}

internal static class RowVersionParser
{
    public static Result<byte[]> Parse(string rowVersion)
    {
        try
        {
            return Convert.FromBase64String(rowVersion);
        }
        catch (FormatException)
        {
            return Result.Failure<byte[]>(InventoryErrors.InvalidRowVersion);
        }
    }
}

internal static class InventoryLimit
{
    public static int Clamp(int? limit, int fallback = 100, int max = 250)
    {
        int value = limit ?? fallback;
        return Math.Clamp(value, 1, max);
    }
}

internal static class InventoryPaging
{
    public static (int Page, int PageSize) Normalize(int page, int pageSize, int max = 100)
    {
        int normalizedPage = page < 1 ? 1 : page;
        int normalizedSize = pageSize < 1 ? 25 : Math.Min(pageSize, max);
        return (normalizedPage, normalizedSize);
    }
}
