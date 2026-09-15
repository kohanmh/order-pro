using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Domain;

public static class CatalogErrors
{
    public static readonly Error IdempotencyKeyRequired =
        Error.Problem("Catalog.IdempotencyKeyRequired", "Idempotency key is required");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Catalog.IdempotencyConflict", "Idempotency key belongs to another payload");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Catalog.InvalidRowVersion", "Invalid row version");
}
