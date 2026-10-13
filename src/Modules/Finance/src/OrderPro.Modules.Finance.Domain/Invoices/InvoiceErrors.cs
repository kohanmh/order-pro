using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Invoices;

public static class InvoiceErrors
{
    public static Error NotFound(Guid invoiceId) =>
        Error.NotFound("Invoices.NotFound", $"The invoice with the identifier {invoiceId} was not found");

    public static readonly Error IdentifiersRequired =
        Error.Problem("Invoices.IdentifiersRequired", "Invoice identifiers are required");

    public static readonly Error InvalidLine =
        Error.Problem("Invoices.InvalidLine", "Invoice item values are invalid");

    public static readonly Error CannotReceivePayment =
        Error.Problem("Invoices.CannotReceivePayment", "Only an issued final invoice can receive payment");

    public static readonly Error InvalidPayment =
        Error.Problem("Invoices.InvalidPayment", "Payment exceeds invoice balance or is invalid");

    public static readonly Error InvalidReversal =
        Error.Problem("Invoices.InvalidReversal", "Reversal exceeds paid amount or is invalid");

    public static readonly Error CannotFinalize =
        Error.Problem("Invoices.CannotFinalize", "invoice_type_cannot_be_finalized");

    public static readonly Error InvalidStatus =
        Error.Problem("Invoices.InvalidStatus", "Invoice payment totals are invalid");

    public static readonly Error InvalidDocumentStatus =
        Error.Problem("Invoices.InvalidDocumentStatus", "Credit totals are invalid");

    public static readonly Error InvalidIdempotencyKey =
        Error.Problem("Invoices.InvalidIdempotencyKey", "Idempotency key is invalid");

    public static readonly Error InvalidPaymentEntry =
        Error.Problem("PaymentLedger.InvalidEntry", "Payment ledger values are invalid");

    public static readonly Error InvalidCurrency =
        Error.Problem("Invoices.InvalidCurrency", "Currency is required");

    public static readonly Error AlreadyExists =
        Error.Conflict("Invoices.AlreadyExists", "An invoice already exists for this order");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Invoices.IdempotencyConflict", "The idempotency key belongs to another invoice operation");

    public static readonly Error WriteConflict =
        Error.Conflict("Invoices.WriteConflict", "A concurrent finance write was detected");

    public static readonly Error PaymentNotFound =
        Error.NotFound("Payments.NotFound", "Payment was not found");

    public static readonly Error ReversalExceedsPayment =
        Error.Problem("Payments.ReversalExceedsPayment", "Reversal exceeds the remaining payment amount");

    public static readonly Error AlreadyVoid =
        Error.Problem("Invoices.AlreadyVoid", "Invoice is already void");

    public static readonly Error CannotVoidSettled =
        Error.Problem("Invoices.CannotVoidSettled", "Invoice with payments or credit notes cannot be voided");

    public static readonly Error VoidReasonRequired =
        Error.Problem("Invoices.VoidReasonRequired", "Void reason is required");

    public static readonly Error VoidRequired =
        Error.Problem("Invoices.VoidRequired", "Void actor and reason are required");

    public static readonly Error CannotVoidWithPayments =
        Error.Problem("Invoices.CannotVoidWithPayments", "Invoice with payments cannot be voided");

    public static readonly Error CannotVoidWithCreditNotes =
        Error.Problem("Invoices.CannotVoidWithCreditNotes", "Invoice with credit notes cannot be voided");
}
