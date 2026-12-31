using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Domain;

namespace OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

internal static partial class PricingOperations
{
    private static Result<IdempotencyExecution<PricingWriteModule, Result<Guid>>> Resource(
        string key, VersionedBusinessFingerprint fingerprint) =>
        Define(key, fingerprint, operation => IdempotencyExecution<PricingWriteModule>.Resource(operation));

    private static Result<IdempotencyExecution<PricingWriteModule, Result>> Receipt(
        string key, VersionedBusinessFingerprint fingerprint) =>
        Define(key, fingerprint, operation =>
            IdempotencyExecution<PricingWriteModule>.Receipt(operation, IdempotencyStorage.ResourceReceipt()));

    private static Result<IdempotencyExecution<PricingWriteModule, TResult>> Define<TResult>(
        string key, VersionedBusinessFingerprint fingerprint,
        Func<IdempotencyOperation<PricingWriteModule>, IdempotencyExecution<PricingWriteModule, TResult>> create) where TResult : Result
    {
        if (!IdempotencyKey.TryCreate(key, out IdempotencyKey? canonical))
        {
            return Result.Failure<IdempotencyExecution<PricingWriteModule, TResult>>(PricingErrors.IdempotencyKeyRequired);
        }

        // Keep both approved fingerprint formats under the original module-wide key.
        return Result.Success(create(new(PricingIdempotencyPolicy.OperationName, canonical.Value, fingerprint)));
    }
}
