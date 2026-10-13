using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Finance.Application.CreditNotes.Queries.GetCreditNotes;

public sealed record GetCreditNotesQuery(
    Guid? InvoiceId,
    int Page = 1,
    int PageSize = 20) : IQuery<PaginatedResult<CreditNoteResponse>>;
