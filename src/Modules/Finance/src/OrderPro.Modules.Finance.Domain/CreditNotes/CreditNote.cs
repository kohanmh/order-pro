
using OrderPro.Modules.Finance.Domain;
using OrderPro.Modules.Finance.Domain.CreditNotes.CreditNoteLines;
using OrderPro.Modules.Finance.Domain.Invoices;
namespace OrderPro.Modules.Finance.Domain.CreditNotes;

public sealed class CreditNote : AggregateRoot
{
    private readonly List<CreditNoteLine> _lines = [];

    private CreditNote()
    {
    }

    private CreditNote(
        Guid id,
        Guid originalInvoiceId,
        Guid? returnRequestId,
        long totalMinorUnits,
        string reason,
        string idempotencyKey,
        DateTime issuedAtUtc)
        : base(id)
    {
        OriginalInvoiceId = originalInvoiceId;
        ReturnRequestId = returnRequestId;
        TotalMinorUnits = totalMinorUnits;
        Reason = reason;
        IdempotencyKey = idempotencyKey;
        IssuedAtUtc = issuedAtUtc;
        Status = CreditNoteStatus.Issued;
    }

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

        return new CreditNote(
            Guid.NewGuid(),
            invoiceId,
            returnRequestId,
            total,
            reasonText.Value,
            idempotencyKey.Value,
            issuedAt);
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
