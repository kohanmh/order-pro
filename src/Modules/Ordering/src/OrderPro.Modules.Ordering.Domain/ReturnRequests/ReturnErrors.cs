
using OrderPro.Modules.Ordering.Domain.Shipments;

namespace OrderPro.Modules.Ordering.Domain.ReturnRequests;

public static class ReturnErrors
{
    public static readonly Error InvalidRequest =
        Error.Problem("Returns.InvalidRequest", "Invalid return request");

    public static readonly Error LinesRequired =
        Error.Problem("Returns.LinesRequired", "Return lines are required");

    public static readonly Error InvalidLine =
        Error.Problem("Returns.InvalidLine", "Invalid return line");

    public static readonly Error InvalidTransition =
        Error.Problem("Returns.InvalidTransition", "invalid_return_transition");

    public static readonly Error NoFinancialLines =
        Error.Problem("Returns.NoFinancialLines", "return_has_no_financial_lines");

    public static readonly Error InvalidQuantity =
        Error.Problem("Returns.InvalidQuantity", "Quantity must be positive");

    public static readonly Error TextTooLong =
        Error.Problem("Returns.TextTooLong", "Text is too long");

    public static readonly Error ReceiptExceedsRequested =
        Error.Problem("Returns.ReceiptExceedsRequested", "return_receipt_exceeds_requested");

    public static readonly Error InvalidReceiptText =
        Error.Problem("Returns.InvalidReceiptText", "Shipment text is invalid");

    public static readonly Error AlreadyResolved =
        Error.Problem("Returns.AlreadyResolved", "liability_already_resolved");

    public static readonly Error NegativePrice =
        Error.Problem("Returns.NegativePrice", "Unit price cannot be negative");

    public static Error NotFound(Guid returnId) =>
        Error.NotFound("Returns.NotFound", $"The return with the identifier {returnId} was not found");

    public static readonly Error ItemsImmutable =
        Error.Problem("Returns.ItemsImmutable", "return_items_are_immutable");

    public static readonly Error NotApproved =
        Error.Problem("Returns.NotApproved", "return_not_approved");

    public static readonly Error ItemsRequired =
        Error.Problem("Returns.ItemsRequired", "Return items are required.");

    public static readonly Error ReceiptLinesRequired =
        Error.Problem("Returns.ReceiptLinesRequired", "Return receipt lines are required.");

    public static readonly Error LiabilityRouteMismatch =
        Error.Problem("Returns.LiabilityRouteMismatch", "liability_route_driver_mismatch");

    public static Error LiabilityNotFound(Guid id) =>
        Error.NotFound("Returns.LiabilityNotFound", $"The liability with the identifier {id} was not found");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Returns.ConcurrencyConflict", "Return changed since it was loaded");

    public static readonly Error Conflict =
        Error.Conflict("Returns.Conflict", "Return could not be saved");

    public static readonly Error RequiresDeliveredOrder =
        Error.Problem("Returns.RequiresDeliveredOrder", "return_requires_delivered_order");

    public static readonly Error OrderLineMismatch =
        Error.Problem("Returns.OrderLineMismatch", "return_order_line_mismatch");

    public static readonly Error QuantityExceedsRequest =
        Error.Problem("Returns.QuantityExceedsRequest", "return_quantity_exceeds_request");

    public static readonly Error SnapshotMismatch =
        Error.Problem("Returns.SnapshotMismatch", "return_snapshot_mismatch");

    public static readonly Error LineNotFound =
        Error.NotFound("Returns.LineNotFound", "order_line_not_found");

    public static Error ItemNotFound(Guid itemId) =>
        Error.NotFound("Returns.ItemNotFound", $"The return item with the identifier {itemId} was not found");

    public static readonly Error InvalidCondition =
        Error.Problem("Returns.InvalidCondition", "Return condition or resolution is invalid.");

    public static readonly Error LiabilityPriceMismatch =
        Error.Problem("Returns.LiabilityPriceMismatch", "liability_must_use_order_price");
}
