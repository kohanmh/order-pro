using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

internal sealed class OrderingIdempotencyPolicy : IIdempotencyPolicy<OrderingWriteModule>
{
    public Error KeyRequired => OrderingErrors.IdempotencyKeyRequired;
    public Error Conflict(string operationName) => OrderingErrors.IdempotencyConflict;
    // Preserve the legacy globally unique (Operation, Key), including the exact prefixed cart key.
    public IdempotencyIdentity CreateIdentity(string operationName, string key) => new(operationName, "global", key);
}
