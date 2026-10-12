using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Orders;

public static class OrderErrors
{
    public static Error NotFound(Guid orderId) =>
        Error.NotFound("Orders.NotFound", $"The order with the identifier {orderId} was not found");

    public static Error ItemNotFound(Guid orderItemId) =>
        Error.NotFound("Orders.ItemNotFound", $"The order item with the identifier {orderItemId} was not found");

    public static readonly Error CustomerRequired =
        Error.Problem("Orders.CustomerRequired", "Customer identifier is required");

    public static readonly Error EmptyOrder =
        Error.Problem("Orders.EmptyOrder", "An empty order cannot be submitted");

    public static readonly Error InvalidTransition =
        Error.Problem("Orders.InvalidTransition", "Invalid order transition");

    public static readonly Error OnlyDraftCanSubmit =
        Error.Problem("Orders.OnlyDraftCanSubmit", "Only a draft order can be submitted");

    public static readonly Error LineIdentifiersRequired =
        Error.Problem("Orders.LineIdentifiersRequired", "Order line identifiers are required");

    public static readonly Error QuantityMustBePositive =
        Error.Problem("Orders.QuantityMustBePositive", "Quantity must be positive");

    public static readonly Error PriceSnapshotNotEffective =
        Error.Problem("Orders.PriceSnapshotNotEffective", "The pricing snapshot must be effective at checkout");

    public static readonly Error CurrencyMismatch =
        Error.Problem("Orders.CurrencyMismatch", "All order lines must use the same currency");

    public static readonly Error DuplicateLine =
        Error.Problem("Orders.DuplicateLine", "An order line with the same identifier already exists");

    public static readonly Error NegativePrice =
        Error.Problem("Orders.NegativePrice", "Unit price cannot be negative");

    public static readonly Error FulfillmentInconsistent =
        Error.Problem("Orders.FulfillmentInconsistent", "Order line fulfillment is inconsistent");

    public static readonly Error FulfillmentAlreadyRecorded =
        Error.Problem("Orders.FulfillmentAlreadyRecorded", "Order line fulfillment is already recorded");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Orders.ConcurrencyConflict", "Order changed since it was loaded");

    public static readonly Error Conflict =
        Error.Conflict("Orders.Conflict", "Order could not be saved");

    public static readonly Error StoreRequired =
        Error.Problem("Orders.StoreRequired", "An active store is required.");

    public static readonly Error NotesTooLong =
        Error.Problem("Orders.NotesTooLong", "Order notes are too long.");

    public static readonly Error InvalidCursor =
        Error.Problem("Orders.InvalidCursor", "Cursor value is invalid.");

    public static readonly Error InvalidSearchStatus =
        Error.Problem("Orders.InvalidSearchStatus", "Status filter is invalid");
}
