using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;

namespace OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;

internal sealed record IdempotencyDecision(bool ShouldReplay, Guid ResourceId, Error? Error, BusinessIdempotencyResult? Reservation = null)
{
    public static IdempotencyDecision Proceed(BusinessIdempotencyResult? reservation = null) => new(false, Guid.Empty, null, reservation);

    public static IdempotencyDecision Replay(Guid resourceId) => new(true, resourceId, null);

    public static IdempotencyDecision Fail(Error error) => new(false, Guid.Empty, error);
}

internal static class InventoryOperationGuard
{
    public static async Task<IdempotencyDecision> EvaluateAsync(IBusinessIdempotencyStore<InventoryWriteModule> operations,
        string operation, string key, VersionedBusinessFingerprint fingerprint, CancellationToken cancellationToken)
    {
        string normalized = (key ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 160)
        {
            return IdempotencyDecision.Fail(InventoryErrors.IdempotencyKeyRequired);
        }
        Result<BusinessIdempotencyRequest> request = CreateRequest(operation, normalized, fingerprint);
        if (request.IsFailure)
        {
            return IdempotencyDecision.Fail(request.Error);
        }
        BusinessIdempotencyResult result = await operations.InspectAsync(request.Value, cancellationToken);
        return result.Status switch
        {
            BusinessIdempotencyStatus.Available => IdempotencyDecision.Proceed(),
            BusinessIdempotencyStatus.Replay when result.ResourceId is Guid id => IdempotencyDecision.Replay(id),
            _ => IdempotencyDecision.Fail(InventoryErrors.IdempotencyConflict)
        };
    }

    public static async Task<IdempotencyDecision> ReserveAsync(IBusinessIdempotencyStore<InventoryWriteModule> operations,
        string operation, string key, VersionedBusinessFingerprint fingerprint, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Trim().Length > 160)
        {
            return IdempotencyDecision.Fail(InventoryErrors.IdempotencyKeyRequired);
        }
        Result<BusinessIdempotencyRequest> request = CreateRequest(operation, key, fingerprint);
        if (request.IsFailure)
        {
            return IdempotencyDecision.Fail(request.Error);
        }
        BusinessIdempotencyResult result = await operations.ReserveAsync(request.Value, cancellationToken);
        return result.Status switch
        {
            BusinessIdempotencyStatus.Reserved => IdempotencyDecision.Proceed(result),
            BusinessIdempotencyStatus.Replay when result.ResourceId is Guid id => IdempotencyDecision.Replay(id),
            _ => IdempotencyDecision.Fail(InventoryErrors.IdempotencyConflict)
        };
    }

    public static Result Complete(IBusinessIdempotencyStore<InventoryWriteModule> operations,
        IdempotencyDecision decision, Guid resourceId, DateTime now)
    {
        if (resourceId == Guid.Empty)
        {
            return Result.Failure(InventoryDocumentErrors.IdentifiersRequired);
        }
        if (decision.Reservation is not { Status: BusinessIdempotencyStatus.Reserved } reservation)
        {
            return Result.Failure(InventoryErrors.IdempotencyConflict);
        }
        operations.Complete(reservation, resourceId, now);
        return Result.Success();
    }

    internal static Result<BusinessIdempotencyRequest> CreateRequest(string operation, string key, VersionedBusinessFingerprint fingerprint)
    {
        if (string.IsNullOrWhiteSpace(operation) || operation.Trim().Length > 50 || string.IsNullOrWhiteSpace(key) || key.Trim().Length > 160)
        {
            return Result.Failure<BusinessIdempotencyRequest>(InventoryDocumentErrors.InvalidOperationText);
        }
        if (!fingerprint.IsValid)
        {
            return Result.Failure<BusinessIdempotencyRequest>(InventoryDocumentErrors.InvalidFingerprint);
        }
        return new BusinessIdempotencyRequest(new IdempotencyIdentity(operation, "global", key), fingerprint.Current, CompatibleFingerprints: [fingerprint.Previous]);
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