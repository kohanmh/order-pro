using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Returns;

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
}
