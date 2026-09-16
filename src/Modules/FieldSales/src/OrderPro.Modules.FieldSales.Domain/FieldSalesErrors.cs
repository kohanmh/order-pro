using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain;

public static class FieldSalesErrors
{
    public static readonly Error ConcurrencyConflict =
        Error.Problem("FieldSales.ConcurrencyConflict", "Row version changed.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("FieldSales.InvalidRowVersion", "Invalid row version");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("FieldSales.IdempotencyConflict", "idempotency_conflict");

    public static readonly Error InvalidCursor =
        Error.Problem("FieldSales.InvalidCursor", "invalid_sync_cursor");
}
