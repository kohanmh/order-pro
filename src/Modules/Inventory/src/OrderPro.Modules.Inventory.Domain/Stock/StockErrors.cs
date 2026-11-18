using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Domain.Stock;

public static class StockErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Stocks.IdentifiersRequired", "Product and warehouse identifiers are required");

    public static readonly Error AlreadyExists =
        Error.Problem(
            "Stocks.AlreadyExists",
            "این محصول قبلاً در این انبار ثبت شده است.");

    public static readonly Error InvalidQuantity =
        Error.Problem("Stocks.InvalidQuantity", "Quantity is invalid");

    public static readonly Error QuarantineExceedsOnHand =
        Error.Problem("Stocks.QuarantineExceedsOnHand", "Quarantine cannot exceed on-hand stock");

    public static readonly Error InsufficientAvailable =
        Error.Problem("Stocks.InsufficientAvailable", "insufficient_available_stock");

    public static readonly Error ReleaseExceedsReserved =
        Error.Problem("Stocks.ReleaseExceedsReserved", "release_exceeds_reserved");

    public static readonly Error CommitExceedsReserved =
        Error.Problem("Stocks.CommitExceedsReserved", "commit_exceeds_reserved");

    public static readonly Error AllocationBroken =
        Error.Problem("Stocks.AllocationBroken", "stock_change_breaks_allocation");

    public static readonly Error InvalidRouteReturn =
        Error.Problem("Stocks.InvalidRouteReturn", "Route return quantities are invalid");

    public static readonly Error ActiveReservations =
        Error.Problem("Stocks.ActiveReservations", "stock_has_active_reservations");

    public static readonly Error InvalidIdempotencyKey =
        Error.Problem("Stocks.InvalidIdempotencyKey", "Idempotency key is required and limited to 180 characters");

    public static readonly Error ReservationExpiryInvalid =
        Error.Problem("StockReservations.ExpiryInvalid", "Reservation expiry must be in the future");

    public static readonly Error ReservationNotActive =
        Error.Problem("StockReservations.NotActive", "reservation_not_active");

    public static readonly Error ReservationNotCommitted =
        Error.Problem("StockReservations.NotCommitted", "reservation_not_committed");

    public static readonly Error LotAllocationNotActive =
        Error.Problem("StockReservationLotAllocations.NotActive", "lot_allocation_not_active");

    public static readonly Error LotAllocationNotCommitted =
        Error.Problem("StockReservationLotAllocations.NotCommitted", "lot_allocation_not_committed");

    public static Error NotFound(Guid stockId) =>
        Error.NotFound("Stocks.NotFound", $"The stock with the identifier {stockId} was not found");

    public static readonly Error StockNotFound =
        Error.NotFound("Stocks.NotFound", "Stock was not found.");

    public static readonly Error InvalidCursor =
        Error.Problem("Stocks.InvalidCursor", "Cursor value is invalid.");

    public static readonly Error StoreRequired =
        Error.Problem("Stocks.StoreRequired", "Store identifier is required");

    public static readonly Error StoreNotFound =
        Error.NotFound("Stocks.StoreNotFound", "Store was not found.");

    public static Error ReservationNotFound(Guid reservationId) =>
        Error.NotFound("StockReservations.NotFound", $"The reservation with the identifier {reservationId} was not found");

    public static readonly Error ReservationLotAllocationIncomplete =
        Error.Problem("StockReservations.LotAllocationIncomplete", "reservation_lot_allocation_incomplete");

    public static readonly Error InvalidTransfer =
        Error.Problem("Stocks.InvalidTransfer", "Transfer input is invalid.");

    public static readonly Error InvalidOperation =
        Error.Problem("Stocks.InvalidOperation", "Stock operation input is invalid.");

    public static readonly Error OrderItemNotFound =
        Error.NotFound("StockReservations.OrderItemNotFound", "Order item snapshot was not found.");

    public static readonly Error OrderItemProductMismatch =
        Error.Problem("StockReservations.OrderItemProductMismatch", "reservation_product_does_not_match_order_item");

    public static readonly Error OrderItemQuantityExceeded =
        Error.Problem("StockReservations.OrderItemQuantityExceeded", "reservation_exceeds_order_item_remaining");

    public static readonly Error OrderingUnavailable =
        Error.Failure("Inventory.OrderingUnavailable", "Ordering snapshot could not be loaded.");
}
