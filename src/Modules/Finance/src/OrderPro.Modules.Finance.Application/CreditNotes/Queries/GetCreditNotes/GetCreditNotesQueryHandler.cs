using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Finance.Application.CreditNotes.Queries.GetCreditNotes;

internal sealed class GetCreditNotesQueryHandler(IGetCreditNotesReadRepository repository)
    : IQueryHandler<GetCreditNotesQuery, PaginatedResult<CreditNoteResponse>>
{
    public async Task<Result<PaginatedResult<CreditNoteResponse>>> Handle(
        GetCreditNotesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        int totalCount = await repository.CountAsync(new { request.InvoiceId, Search = search }, cancellationToken);

        var parameters = new
        {
            request.InvoiceId,
            Search = search,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };
        var rows = (await repository.ListAsync(parameters, cancellationToken))
            .Select(x => new CreditNoteResponse(
                x.Id,
                x.OriginalInvoiceId,
                x.ReturnRequestId,
                x.TotalMinorUnits,
                x.Currency,
                x.Status,
                x.Reason,
                x.IssuedAtUtc,
                Convert.ToBase64String(x.RowVersion),
                false))
            .ToList();

        return new PaginatedResult<CreditNoteResponse>(rows, page, pageSize, totalCount);
    }

    internal sealed record Row(
        Guid Id,
        Guid OriginalInvoiceId,
        Guid? ReturnRequestId,
        long TotalMinorUnits,
        string Currency,
        string Status,
        string Reason,
        DateTime IssuedAtUtc,
        byte[] RowVersion);
}

internal interface IGetCreditNotesReadRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<int> CountAsync(object parameters, CancellationToken cancellationToken);
    Task<IReadOnlyList<GetCreditNotesQueryHandler.Row>> ListAsync(object parameters, CancellationToken cancellationToken);
}
