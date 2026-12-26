using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Finance.Application.CreditNotes.Queries.GetCreditNotes;

internal sealed class GetCreditNotesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCreditNotesQuery, PaginatedResult<CreditNoteResponse>>
{
    public async Task<Result<PaginatedResult<CreditNoteResponse>>> Handle(
        GetCreditNotesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [finance].CreditNotes cn
            INNER JOIN [finance].Invoices i ON i.Id = cn.OriginalInvoiceId
            WHERE (@InvoiceId IS NULL OR cn.OriginalInvoiceId = @InvoiceId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), cn.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), cn.OriginalInvoiceId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), cn.ReturnRequestId) LIKE N'%' + @Search + N'%'
                    OR ISNULL(i.InvoiceNumber, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(cn.Status, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(cn.Reason, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(i.Currency, N'') LIKE N'%' + @Search + N'%'
                  )
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            new { request.InvoiceId, Search = search }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                cn.[Id] AS {nameof(CreditNoteResponse.Id)},
                cn.[OriginalInvoiceId] AS {nameof(CreditNoteResponse.OriginalInvoiceId)},
                cn.[ReturnRequestId] AS {nameof(CreditNoteResponse.ReturnRequestId)},
                cn.[TotalMinorUnits] AS {nameof(CreditNoteResponse.TotalMinorUnits)},
                i.[Currency] AS {nameof(CreditNoteResponse.Currency)},
                cn.[Status] AS {nameof(CreditNoteResponse.Status)},
                cn.[Reason] AS {nameof(CreditNoteResponse.Reason)},
                cn.[IssuedAtUtc] AS {nameof(CreditNoteResponse.IssuedAtUtc)},
                cn.[RowVersion] AS {nameof(CreditNoteResponse.RowVersion)}
            {baseSql}
            ORDER BY cn.[IssuedAtUtc] DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        var parameters = new
        {
            request.InvoiceId,
            Search = search,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };
        var rows = (await connection.QueryAsync<Row>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken)))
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

    private sealed record Row(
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
