using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using System.Security.Cryptography;
using System.Text;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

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
        ICustomerMutationReceiptRepository receipts,
        string key,
        string fingerprint,
        CancellationToken cancellationToken)
    {
        string normalized = key.Trim();
        if (normalized.Length is 0 or > 160)
        {
            return IdempotencyDecision.Fail(CustomerErrors.IdempotencyKeyRequired);
        }

        CustomerMutationReceipt? existing = await receipts.GetByKeyAsync(normalized, cancellationToken);
        if (existing is null)
        {
            return IdempotencyDecision.Proceed();
        }

        return existing.Fingerprint == fingerprint
            ? IdempotencyDecision.Replay(existing.ResourceId)
            : IdempotencyDecision.Fail(CustomerErrors.IdempotencyConflict);
    }
}

internal static class IdentifierNormalizer
{
    public static Guid[] Normalize(IReadOnlyList<Guid>? ids) =>
        (ids ?? []).Where(x => x != Guid.Empty).Distinct().OrderBy(x => x).ToArray();
}
