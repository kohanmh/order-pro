using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

internal static class OrderingIdempotency
{
    // Preserve the historical EventId-only replay contract, independent of the delivery envelope or payload.
    internal static IdempotencyExecution<OrderingWriteModule, Result> DistributorTransferReceipt(Guid eventId) =>
        IdempotencyExecution<OrderingWriteModule>.Receipt(
            new IdempotencyOperation<OrderingWriteModule>("distributor_transfer_status", eventId.ToString("N"),
                BusinessIdempotencyFingerprint.UpgradeUntaggedJson(eventId)),
            IdempotencyReceiptStorage.NoResponse);

    internal static string SnapshotFingerprint(object snapshot) => BusinessIdempotencyFingerprint.ComputeLegacyJsonValue(snapshot, upperCase: true);

    internal static IdempotencyExecution<OrderingWriteModule, Result<Guid>> Define(string operation, string key, object fingerprintSource)
    {
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeJsonValue(fingerprintSource);
        return IdempotencyExecution<OrderingWriteModule>.Resource(new IdempotencyOperation<OrderingWriteModule>(
            operation, key, fingerprint with { Previous = fingerprint.Previous.ToUpperInvariant() }));
    }

    internal static async Task<Result<EvaluatedIdempotency>> EvaluateAsync(
        IBusinessIdempotency<OrderingWriteModule> executor, string operation, string? idempotencyKey,
        object fingerprintSource, CancellationToken cancellationToken)
    {
        Result<string> key = RoutingOperationGuard.NormalizeKey(idempotencyKey);
        if (key.IsFailure)
        {
            return Result.Failure<EvaluatedIdempotency>(key.Error);
        }
        IdempotencyExecution<OrderingWriteModule, Result<Guid>> definition = Define(operation, key.Value, fingerprintSource);
        IdempotencyInspection<Result<Guid>> inspected = await executor.InspectAsync(definition, cancellationToken);
        if (inspected.HasResult && inspected.Result.IsFailure)
        {
            return Result.Failure<EvaluatedIdempotency>(inspected.Result.Error);
        }
        return new EvaluatedIdempotency(inspected.HasResult, inspected.HasResult ? inspected.Result.Value : Guid.Empty, key.Value, string.Empty, definition);
    }

    // Some historical operations construct a current resource response after an early EF save (row version).
    // Both that save and the shared receipt completion remain inside the same owning transaction.
    internal static async Task<Result<T>> ExecuteResourceAsync<T>(
        IBusinessIdempotency<OrderingWriteModule> executor, EvaluatedIdempotency evaluated, IUnitOfWork unitOfWork,
        Func<Action<Guid>, CancellationToken, Task<Result<T>>> fresh,
        Func<Guid, CancellationToken, Task<Result<T>>> replay,
        Error concurrencyError, Error conflictError, CancellationToken cancellationToken)
    {
        IdempotencyExecution<OrderingWriteModule, Result<Guid>> definition = evaluated.Definition
            ?? throw new InvalidOperationException("The business receipt requires a shared operation definition.");
        Result<T>? staged = null;
        Guid resourceId = Guid.Empty;
        Result<Guid> receipt = await unitOfWork.ExecuteSerializableAsync(
            ct => executor.ExecuteAsync(definition, async token =>
            {
                staged = await fresh(id => resourceId = id, token);
                return staged.IsFailure ? Result.Failure<Guid>(staged.Error) : Result.Success(resourceId);
            }, ct), concurrencyError, conflictError, cancellationToken);
        if (receipt.IsFailure)
        {
            return Result.Failure<T>(receipt.Error);
        }
        return staged ?? await replay(receipt.Value, cancellationToken);
    }
    internal static async Task<Result<T>> ExecuteWithinTransactionAsync<T>(
        IBusinessIdempotency<OrderingWriteModule> executor, IdempotencyDecision decision,
        Func<Action<Guid>, CancellationToken, Task<Result<T>>> fresh,
        Func<Guid, CancellationToken, Task<Result<T>>> replay, CancellationToken cancellationToken, bool allowNoReceipt = false)
    {
        IdempotencyExecution<OrderingWriteModule, Result<Guid>> definition = decision.Definition
            ?? throw new InvalidOperationException("The business receipt requires a shared operation definition.");
        Result<T>? staged = null;
        Guid resourceId = Guid.Empty;
        async Task<Result<Guid>> StageAsync(CancellationToken ct)
        {
            staged = await fresh(id => resourceId = id, ct);
            return staged.IsFailure ? Result.Failure<Guid>(staged.Error) : Result.Success(resourceId);
        }
        Result<Guid> receipt = allowNoReceipt
            ? await executor.ExecuteResourceOrReleaseAsync(definition, StageAsync, cancellationToken)
            : await executor.ExecuteAsync(definition, StageAsync, cancellationToken);
        return receipt.IsFailure ? Result.Failure<T>(receipt.Error) : staged ?? await replay(receipt.Value, cancellationToken);
    }

}

internal sealed record EvaluatedIdempotency(
    bool ShouldReplay,
    Guid ResourceId,
    string Key,
    string Fingerprint,
    IdempotencyExecution<OrderingWriteModule, Result<Guid>>? Definition = null);
