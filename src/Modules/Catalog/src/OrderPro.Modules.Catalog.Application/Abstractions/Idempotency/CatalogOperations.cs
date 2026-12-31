using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Domain;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

internal static partial class CatalogOperations
{
    // The nested untagged JSON digest is part of the stored Catalog fingerprint.
    internal static string Fingerprint(string operation, params object?[] values) =>
        BusinessIdempotencyFingerprint.Compute(operation, values);

    private static Result<IdempotencyExecution<CatalogWriteModule, Result<Guid>>> Resource(
        string key, ICatalogMutationActor actor, string fingerprint) =>
        Define(key, actor, fingerprint, operation => IdempotencyExecution<CatalogWriteModule>.Resource(operation));

    private static Result<IdempotencyExecution<CatalogWriteModule, Result>> Receipt(
        string key, ICatalogMutationActor actor, string fingerprint) =>
        Define(key, actor, fingerprint, operation =>
            IdempotencyExecution<CatalogWriteModule>.Receipt(operation, IdempotencyStorage.ResourceReceipt()));

    private static Result<IdempotencyExecution<CatalogWriteModule, TResult>> Define<TResult>(
        string key, ICatalogMutationActor actor, string fingerprint,
        Func<IdempotencyOperation<CatalogWriteModule>, IdempotencyExecution<CatalogWriteModule, TResult>> create)
        where TResult : Result
    {
        string? actorId = actor.GetActor();
        if (!IdempotencyKey.TryCreate(key, out IdempotencyKey? canonical))
        {
            return Result.Failure<IdempotencyExecution<CatalogWriteModule, TResult>>(CatalogErrors.IdempotencyKeyRequired);
        }
        if (actorId is null)
        {
            return Result.Failure<IdempotencyExecution<CatalogWriteModule, TResult>>(CatalogErrors.IdempotencyConflict);
        }

        // The identity is module-wide across commands and actors. Missing actor evidence
        // or mismatched historical fingerprints must never make a key available again.
        string bound = BusinessIdempotencyFingerprint.ComputeVersion2("catalog-mutation-v2", actorId, fingerprint);
        return Result.Success(create(new(CatalogIdempotencyPolicy.OperationName, canonical.Value, bound)));
    }
}
