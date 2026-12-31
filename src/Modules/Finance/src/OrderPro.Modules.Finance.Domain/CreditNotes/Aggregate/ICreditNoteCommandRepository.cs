using OrderPro.Modules.Finance.Domain.CreditNotes.CreditNoteLines;

namespace OrderPro.Modules.Finance.Domain.CreditNotes;

public interface ICreditNoteCommandRepository : IGenericCommandRepository<CreditNote, Guid>
{
    Task<IReadOnlyList<CreditNoteLine>> GetIssuedLinesForInvoiceAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default);

    void InsertLine(CreditNoteLine line);

    void SetOriginalRowVersion(CreditNote note, byte[] rowVersion);
}
