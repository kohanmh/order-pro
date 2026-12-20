using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using System.Security.Cryptography;
using System.Text;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency;

internal static class IdempotencyGuard
{
    public static async Task<IdempotencyDecision> EvaluateAsync(
        ICustomerMutationReceiptCommandRepository receipts,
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
