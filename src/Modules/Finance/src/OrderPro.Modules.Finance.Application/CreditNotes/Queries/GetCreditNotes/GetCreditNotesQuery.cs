using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Finance.Application.CreditNotes.Queries.GetCreditNotes;

public sealed record GetCreditNotesQuery(Guid? InvoiceId) : IQuery<IReadOnlyList<CreditNoteResponse>>;
