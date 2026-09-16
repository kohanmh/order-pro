using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Domain.Invoices;

namespace OrderPro.Modules.Finance.Domain.CreditNotes;

public enum CreditNoteStatus
{
    Issued,
    Void
}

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

public sealed class CreditNote : Entity
{
    private readonly List<CreditNoteLine> _lines = [];

    private CreditNote()
    {
    }

    public Guid Id { get; private set; }
    public Guid OriginalInvoiceId { get; private set; }
    public Guid? ReturnRequestId { get; private set; }
    public long TotalMinorUnits { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public string IdempotencyKey { get; private set; } = string.Empty;
    public DateTime IssuedAtUtc { get; private set; }
    public CreditNoteStatus Status { get; private set; }
    public Guid? VoidedBy { get; private set; }
    public DateTime? VoidedAtUtc { get; private set; }
    public string VoidReason { get; private set; } = string.Empty;
    public byte[] RowVersion { get; private set; } = [];

    public Invoice OriginalInvoice { get; private set; } = null!;
    public IReadOnlyCollection<CreditNoteLine> Lines => _lines.AsReadOnly();

    public static Result<CreditNote> Issue(
        Guid invoiceId,
        Guid? returnRequestId,
        long total,
        string reason,
        string key,
        DateTime issuedAt)
    {
        if (invoiceId == Guid.Empty || total <= 0)
        {
            return Result.Failure<CreditNote>(CreditNoteErrors.InvalidValues);
        }

        Result<string> reasonText = FinanceText.Required(reason, 2000, CreditNoteErrors.InvalidValues);
        if (reasonText.IsFailure)
        {
            return Result.Failure<CreditNote>(reasonText.Error);
        }

        Result<string> idempotencyKey = FinanceText.Required(key, 160, CreditNoteErrors.InvalidValues);
        if (idempotencyKey.IsFailure)
        {
            return Result.Failure<CreditNote>(idempotencyKey.Error);
        }

        return new CreditNote
        {
            Id = Guid.NewGuid(),
            OriginalInvoiceId = invoiceId,
            ReturnRequestId = returnRequestId,
            TotalMinorUnits = total,
            Reason = reasonText.Value,
            IdempotencyKey = idempotencyKey.Value,
            IssuedAtUtc = issuedAt,
            Status = CreditNoteStatus.Issued
        };
    }

    public Result Void(Guid actor, string reason, DateTime now)
    {
        if (Status == CreditNoteStatus.Void)
        {
            return Result.Failure(CreditNoteErrors.AlreadyVoid);
        }

        if (actor == Guid.Empty)
        {
            return Result.Failure(CreditNoteErrors.VoidRequired);
        }

        Result<string> voidReason = FinanceText.Required(reason, 2000, CreditNoteErrors.VoidRequired);
        if (voidReason.IsFailure)
        {
            return voidReason;
        }

        Status = CreditNoteStatus.Void;
        VoidedBy = actor;
        VoidedAtUtc = now;
        VoidReason = voidReason.Value;
        return Result.Success();
    }
}

public sealed class CreditNoteLine : Entity
{
    private CreditNoteLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid CreditNoteId { get; private set; }
    public Guid ProductId { get; private set; }
    public int Quantity { get; private set; }
    public long UnitPriceMinorUnits { get; private set; }
    public long DiscountMinorUnits { get; private set; }
    public decimal TaxPercent { get; private set; }
    public long TaxMinorUnits { get; private set; }

    public CreditNote CreditNote { get; private set; } = null!;
    public long NetMinorUnits => (long)Quantity * UnitPriceMinorUnits - DiscountMinorUnits + TaxMinorUnits;

    public static Result<CreditNoteLine> Create(
        Guid creditNoteId,
        Guid productId,
        int quantity,
        long unitPrice,
        long discount,
        decimal taxPercent,
        long tax)
    {
        if (quantity <= 0 || unitPrice < 0 || discount < 0 || taxPercent < 0 || tax < 0)
        {
            return Result.Failure<CreditNoteLine>(CreditNoteErrors.InvalidLine);
        }

        return new CreditNoteLine
        {
            Id = Guid.NewGuid(),
            CreditNoteId = creditNoteId,
            ProductId = productId,
            Quantity = quantity,
            UnitPriceMinorUnits = unitPrice,
            DiscountMinorUnits = discount,
            TaxPercent = taxPercent,
            TaxMinorUnits = tax
        };
    }
}
