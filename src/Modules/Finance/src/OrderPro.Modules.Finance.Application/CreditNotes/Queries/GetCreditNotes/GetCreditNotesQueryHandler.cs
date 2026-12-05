using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Application.CreditNotes.Queries.GetCreditNotes;

internal sealed class GetCreditNotesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCreditNotesQuery, PaginatedResult<CreditNoteResponse>>
{
    public async Task<Result<PaginatedResult<CreditNoteResponse>>> Handle(
        GetCreditNotesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [finance].CreditNotes cn
            INNER JOIN [finance].Invoices i ON i.Id = cn.OriginalInvoiceId
            WHERE (@InvoiceId IS NULL OR cn.OriginalInvoiceId = @InvoiceId)
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            new { request.InvoiceId }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                cn.Id,
                cn.OriginalInvoiceId,
                cn.ReturnRequestId,
                cn.TotalMinorUnits,
                i.Currency,
                cn.Status,
                cn.Reason,
                cn.IssuedAtUtc,
                cn.RowVersion
            {baseSql}
            ORDER BY cn.IssuedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await connection.QueryAsync<Row>(new CommandDefinition(
            dataSql,
            new
            {
                request.InvoiceId,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            }, cancellationToken: cancellationToken)))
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
