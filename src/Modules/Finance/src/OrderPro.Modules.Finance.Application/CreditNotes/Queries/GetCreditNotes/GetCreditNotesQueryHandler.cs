using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Application.CreditNotes.Queries.GetCreditNotes;

internal sealed class GetCreditNotesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCreditNotesQuery, IReadOnlyList<CreditNoteResponse>>
{
    public async Task<Result<IReadOnlyList<CreditNoteResponse>>> Handle(
        GetCreditNotesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (500)
                cn.Id,
                cn.OriginalInvoiceId,
                cn.ReturnRequestId,
                cn.TotalMinorUnits,
                i.Currency,
                cn.Status,
                cn.Reason,
                cn.IssuedAtUtc,
                cn.RowVersion
            FROM [finance].CreditNotes cn
            INNER JOIN [finance].Invoices i ON i.Id = cn.OriginalInvoiceId
            WHERE (@InvoiceId IS NULL OR cn.OriginalInvoiceId = @InvoiceId)
            ORDER BY cn.IssuedAtUtc DESC
            """;
        var rows = (await connection.QueryAsync<Row>(sql, new { request.InvoiceId }))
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
        return rows;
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
