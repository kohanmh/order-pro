using OrderPro.Modules.Finance.Domain.CreditNotes.CreditNoteLines;

namespace OrderPro.Modules.Finance.Domain.CreditNotes;

public interface ICreditNoteRepository
{
    Task<CreditNote?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CreditNoteLine>> GetIssuedLinesForInvoiceAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default);

    void Insert(CreditNote note);

    void InsertLine(CreditNoteLine line);

    void SetOriginalRowVersion(CreditNote note, byte[] rowVersion);
}
