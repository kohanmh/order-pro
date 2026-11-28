using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Domain.Lots;

public static class InventoryLotErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("InventoryLots.IdentifiersRequired", "Lot identifiers are required");

    public static readonly Error InvalidLotNumber =
        Error.Problem("InventoryLots.InvalidLotNumber", "Lot number is invalid");

    public static readonly Error ExpiryBeforeManufacture =
        Error.Problem("InventoryLots.ExpiryBeforeManufacture", "Expiry cannot precede manufacture date");

    public static readonly Error InvalidQuantity =
        Error.Problem("InventoryLots.InvalidQuantity", "Lot quantity is invalid");

    public static readonly Error InvalidCost =
        Error.Problem("InventoryLots.InvalidCost", "Unit cost cannot be negative");

    public static readonly Error TextTooLong =
        Error.Problem("InventoryLots.TextTooLong", "Text is too long");

    public static readonly Error InsufficientLotStock =
        Error.Problem("InventoryLots.InsufficientLotStock", "insufficient_lot_stock");

    public static readonly Error InsufficientSellable =
        Error.Problem("InventoryLots.InsufficientSellable", "insufficient_sellable_lot_stock");

    public static readonly Error ReleaseExceedsReserved =
        Error.Problem("InventoryLots.ReleaseExceedsReserved", "lot_release_exceeds_reserved");

    public static readonly Error CommitExceedsReserved =
        Error.Problem("InventoryLots.CommitExceedsReserved", "lot_commit_exceeds_reserved");

    public static readonly Error CountBelowReserved =
        Error.Problem("InventoryLots.CountBelowReserved", "count_below_reserved_quantity");

    public static readonly Error ActorRequired =
        Error.Problem("InventoryLots.ActorRequired", "Actor is required");

    public static readonly Error FefoScopeRequired =
        Error.Problem("InventoryLots.FefoScopeRequired", "FEFO scope identifiers are required");

    public static Error NotFound(Guid lotId) =>
        Error.NotFound("InventoryLots.NotFound", $"The lot with the identifier {lotId} was not found");

    public static readonly Error NotQuarantined =
        Error.Problem("InventoryLots.NotQuarantined", "lot_not_quarantined");

    public static readonly Error InvalidStatus =
        Error.Problem("InventoryLots.InvalidStatus", "Lot status is invalid.");

    public static readonly Error StockMissing =
        Error.NotFound("InventoryLots.StockMissing", "Aggregate stock for the lot was not found.");

    public static readonly Error InspectionRequired =
        Error.Problem("InventoryLots.InspectionRequired", "quality_inspection_reference_required");

    public static readonly Error InspectionNotSellable =
        Error.Problem("InventoryLots.InspectionNotSellable", "quality_inspection_must_be_sellable");

    public static readonly Error ExpiredCannotRelease =
        Error.Problem("InventoryLots.ExpiredCannotRelease", "expired_lot_cannot_be_released");

    public static readonly Error QuarantineBalanceMismatch =
        Error.Problem("InventoryLots.QuarantineBalanceMismatch", "aggregate_quarantine_does_not_cover_lot");
}
