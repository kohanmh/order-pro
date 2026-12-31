using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Queries;

namespace OrderPro.Modules.Finance.Infrastructure.Invoices.Queries;

internal sealed class PaymentQueryRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : IPaymentQueryRepository
{
    public Task<PaymentResponse?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                p.[Id] AS {nameof(PaymentResponse.Id)},
                p.[InvoiceId] AS {nameof(PaymentResponse.InvoiceId)},
                p.[ParentPaymentId] AS {nameof(PaymentResponse.ParentPaymentId)},
                p.[Type] AS {nameof(PaymentResponse.Type)},
                p.[AmountMinorUnits] AS {nameof(PaymentResponse.AmountMinorUnits)},
                p.[Method] AS {nameof(PaymentResponse.Method)},
                p.[Reference] AS {nameof(PaymentResponse.Reference)},
                p.[OccurredAtUtc] AS {nameof(PaymentResponse.OccurredAtUtc)},
                ISNULL(i.[InvoiceNumber], '') AS {nameof(PaymentResponse.InvoiceNumber)}
            FROM [finance].[PaymentLedger] AS p
            LEFT JOIN [finance].[Invoices] AS i ON i.[Id] = p.[InvoiceId]
            WHERE p.[Id] = @Id;
            """;
        return executor.QuerySingleOrDefaultAsync<PaymentResponse>(QueryConsistency.Strong, "finance.GetPayment", sql, new { Id = id }, cancellationToken);
    }

    public Task<IReadOnlyList<PaymentResponse>> ListAsync(Guid? invoiceId, string? type, string? search, Guid after, int take, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT TOP (@Take)
                p.[Id] AS {nameof(PaymentResponse.Id)},
                p.[InvoiceId] AS {nameof(PaymentResponse.InvoiceId)},
                p.[ParentPaymentId] AS {nameof(PaymentResponse.ParentPaymentId)},
                p.[Type] AS {nameof(PaymentResponse.Type)},
                p.[AmountMinorUnits] AS {nameof(PaymentResponse.AmountMinorUnits)},
                p.[Method] AS {nameof(PaymentResponse.Method)},
                p.[Reference] AS {nameof(PaymentResponse.Reference)},
                p.[OccurredAtUtc] AS {nameof(PaymentResponse.OccurredAtUtc)},
                ISNULL(i.[InvoiceNumber], '') AS {nameof(PaymentResponse.InvoiceNumber)}
            FROM [finance].[PaymentLedger] AS p
            LEFT JOIN [finance].[Invoices] AS i ON i.[Id] = p.[InvoiceId]
            WHERE p.[Id] > @After
              AND (@InvoiceId IS NULL OR p.[InvoiceId] = @InvoiceId)
              AND (@Type IS NULL OR p.[Type] = @Type)
              AND (
                    @Search IS NULL
                    OR ISNULL(i.[InvoiceNumber], '') LIKE N'%' + @Search + N'%'
                    OR p.[Type] LIKE N'%' + @Search + N'%'
                    OR p.[Method] LIKE N'%' + @Search + N'%'
                    OR p.[Reference] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), p.[Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), p.[InvoiceId]) LIKE N'%' + @Search + N'%'
                  )
            ORDER BY p.[Id];
            """;
        return executor.QueryAsync<PaymentResponse>(QueryConsistency.Strong, "finance.GetPayments", sql,
            new { InvoiceId = invoiceId, Type = type, Search = search, After = after, Take = take }, cancellationToken);
    }
}
