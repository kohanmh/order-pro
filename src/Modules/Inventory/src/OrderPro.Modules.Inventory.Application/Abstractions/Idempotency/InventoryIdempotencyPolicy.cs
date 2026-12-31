using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;

namespace OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;

internal sealed class InventoryIdempotencyPolicy : IIdempotencyPolicy<InventoryWriteModule>
{
    public Error KeyRequired => InventoryErrors.IdempotencyKeyRequired;
    public Error Conflict(string operationName) => InventoryErrors.IdempotencyConflict;
    public IdempotencyIdentity CreateIdentity(string operationName, string key) => new(operationName, "global", key);
}
