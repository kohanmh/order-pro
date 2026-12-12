using OrderPro.Modules.Finance.Domain.Invoices;

namespace OrderPro.Modules.Finance.Application.Invoices.Queries.GetPayment;

internal sealed class GetPaymentQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetPaymentQuery, PaymentResponse>
{
    public async Task<Result<PaymentResponse>> Handle(
        GetPaymentQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            $"""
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
        PaymentResponse? row = await connection.QuerySingleOrDefaultAsync<PaymentResponse>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));

        if (row is null)
        {
            Result.Failure<PaymentResponse>(InvoiceErrors.PaymentNotFound);
        }

        return row;
    }
}
