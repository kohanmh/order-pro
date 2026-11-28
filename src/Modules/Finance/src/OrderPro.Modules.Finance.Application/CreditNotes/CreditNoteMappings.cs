
using OrderPro.Modules.Finance.Domain.CreditNotes;
namespace OrderPro.Modules.Finance.Application.CreditNotes;

public sealed record CreditNoteResponse(
    Guid Id,
    Guid OriginalInvoiceId,
    Guid? ReturnRequestId,
    long TotalMinorUnits,
    string Currency,
    string Status,
    string Reason,
    DateTime IssuedAtUtc,
    string RowVersion,
    bool Replayed);

internal static class CreditNoteMappings
{
    public static CreditNoteResponse Map(CreditNote note, string currency, bool replayed) =>
        new(
            note.Id,
            note.OriginalInvoiceId,
            note.ReturnRequestId,
            note.TotalMinorUnits,
            currency,
            note.Status.ToString(),
            note.Reason,
            note.IssuedAtUtc,
            Convert.ToBase64String(note.RowVersion),
            replayed);
}
