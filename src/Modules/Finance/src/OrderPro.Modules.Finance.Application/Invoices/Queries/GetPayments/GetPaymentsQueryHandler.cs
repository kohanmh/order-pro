using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Invoices.Queries.GetPayments;

internal sealed class GetPaymentsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetPaymentsQuery, FinancePageResponse<PaymentResponse>>
{
    public async Task<Result<FinancePageResponse<PaymentResponse>>> Handle(
        GetPaymentsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int limit = FinanceLimit.Clamp(request.Limit);
        Guid after = FinanceLimit.Cursor(request.Cursor);
        string? type = string.IsNullOrWhiteSpace(request.Type) ? null : request.Type.Trim();
        string sql =
           $"""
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
            ORDER BY p.[Id];
            """;
        List<PaymentResponse> rows = (await connection.QueryAsync<PaymentResponse>(new CommandDefinition(sql, new
        {
            Take = limit + 1,
            After = after,
            request.InvoiceId,
            Type = type
        }, cancellationToken: cancellationToken))).AsList();
        return FinancePage.Create(rows, limit, x => x.Id);
    }
}
