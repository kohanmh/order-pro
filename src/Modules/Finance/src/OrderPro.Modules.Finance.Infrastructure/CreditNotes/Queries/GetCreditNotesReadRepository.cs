using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.CreditNotes;
using OrderPro.Modules.Finance.Application.CreditNotes.Queries.GetCreditNotes;
using static OrderPro.Modules.Finance.Application.CreditNotes.Queries.GetCreditNotes.GetCreditNotesQueryHandler;

namespace OrderPro.Modules.Finance.Infrastructure.CreditNotes.Queries;

internal sealed class GetCreditNotesReadRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : IGetCreditNotesReadRepository
{
    private const string BaseSql = """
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

    public Task<int> CountAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"SELECT COUNT(*) {BaseSql};";
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "finance.GetCreditNotes.Count", sql, parameters, cancellationToken);
    }

    public Task<IReadOnlyList<GetCreditNotesQueryHandler.Row>> ListAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"""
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
            {BaseSql}
            ORDER BY cn.[IssuedAtUtc] DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        return executor.QueryAsync<GetCreditNotesQueryHandler.Row>(QueryConsistency.Strong, "finance.GetCreditNotes.List", sql, parameters, cancellationToken);
    }
}
