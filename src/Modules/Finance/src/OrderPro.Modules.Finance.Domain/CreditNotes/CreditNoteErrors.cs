
namespace OrderPro.Modules.Finance.Domain.CreditNotes;

public static class CreditNoteErrors
{
    public static readonly Error InvalidValues =
        Error.Problem("CreditNotes.InvalidValues", "Credit note values are invalid");

    public static readonly Error AlreadyVoid =
        Error.Problem("CreditNotes.AlreadyVoid", "credit_note_already_void");

    public static readonly Error VoidRequired =
        Error.Problem("CreditNotes.VoidRequired", "Void actor and reason are required");

    public static readonly Error InvalidLine =
        Error.Problem("CreditNotes.InvalidLine", "Credit note line values are invalid");

    public static readonly Error NotFound =
        Error.NotFound("CreditNotes.NotFound", "Credit note was not found");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("CreditNotes.IdempotencyConflict", "The idempotency key belongs to another credit-note operation");

    public static readonly Error WriteConflict =
        Error.Conflict("CreditNotes.WriteConflict", "A concurrent finance write was detected");

    public static readonly Error ConcurrencyConflict =
        Error.Problem("CreditNotes.ConcurrencyConflict", "Row version changed");

    public static readonly Error InvalidRowVersion =
        Error.Problem("CreditNotes.InvalidRowVersion", "Invalid row version");

    public static readonly Error LineExceedsOriginal =
        Error.Problem("CreditNotes.LineExceedsOriginal", "credit_line_exceeds_original_invoice");

    public static readonly Error ExceedsInvoiceBalance =
        Error.Problem("CreditNotes.ExceedsInvoiceBalance", "credit_exceeds_invoice_balance");

    public static readonly Error InvalidLineCount =
        Error.Problem("CreditNotes.InvalidLineCount", "Credit note requires 1 to 500 lines");
}
