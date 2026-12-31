using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;

namespace OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;

internal static partial class InventoryOperations
{
    internal const string DispatchTransfer = "dispatch_transfer";
    internal const string ReceiveTransfer = "receive_transfer";

    internal static Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> Resource(
        string operation, string key, VersionedBusinessFingerprint fingerprint) =>
        Define(operation, key, fingerprint, value => IdempotencyExecution<InventoryWriteModule>.Resource(value));

    private static Result<IdempotencyExecution<InventoryWriteModule, TResult>> Define<TResult>(
        string operation, string key, VersionedBusinessFingerprint fingerprint,
        Func<IdempotencyOperation<InventoryWriteModule>, IdempotencyExecution<InventoryWriteModule, TResult>> create)
        where TResult : Result
    {
        if (!IdempotencyKey.TryCreate(key, out IdempotencyKey? canonical))
        {
            return Result.Failure<IdempotencyExecution<InventoryWriteModule, TResult>>(InventoryErrors.IdempotencyKeyRequired);
        }
        if (!fingerprint.IsValid)
        {
            return Result.Failure<IdempotencyExecution<InventoryWriteModule, TResult>>(InventoryDocumentErrors.InvalidFingerprint);
        }
        return Result.Success(create(new(operation, canonical.Value, fingerprint)));
    }
}
