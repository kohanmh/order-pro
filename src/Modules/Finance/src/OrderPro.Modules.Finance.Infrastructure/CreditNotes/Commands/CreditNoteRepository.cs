using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.CreditNotes.CreditNoteLines;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.Infrastructure.Finance;

internal sealed class CreditNoteRepository(CommandRepositoryContext<FinanceDbContext> session)
    : GenericCommandRepository<CreditNote, Guid, FinanceDbContext>(session), ICreditNoteCommandRepository
{
    public async Task<IReadOnlyList<CreditNoteLine>> GetIssuedLinesForInvoiceAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        return await LoadRelatedByKeysAsync<CreditNoteLine, Guid>(
            x => x.OriginalInvoiceId == invoiceId && x.Status == CreditNoteStatus.Issued,
            x => x.Id, line => line.CreditNoteId, cancellationToken);
    }

    public void InsertLine(CreditNoteLine line) => AddRelated(line);

    public void SetOriginalRowVersion(CreditNote note, byte[] rowVersion) =>
        SetOriginalValue(note, x => x.RowVersion, rowVersion);
}
