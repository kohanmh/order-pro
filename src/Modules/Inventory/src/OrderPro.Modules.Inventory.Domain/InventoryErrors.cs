using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Domain;

public static class InventoryErrors
{
    public static readonly Error IdempotencyKeyRequired =
        Error.Problem("Inventory.IdempotencyKeyRequired", "Idempotency key is required");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Inventory.IdempotencyConflict", "idempotency_conflict");

    public static readonly Error ConcurrencyConflict =
        Error.Problem("Inventory.ConcurrencyConflict", "Row version changed.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Inventory.InvalidRowVersion", "Invalid row version");

    public static readonly Error SnapshotNotFound =
        Error.NotFound("Inventory.SnapshotNotFound", "Related ordering snapshot was not found.");
}
