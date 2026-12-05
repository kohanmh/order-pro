using OrderPro.Modules.Finance.Domain.Invoices;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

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
            """
            SELECT
                p.Id, p.InvoiceId, p.ParentPaymentId, p.Type, p.AmountMinorUnits, p.Method, p.Reference,
                p.OccurredAtUtc, ISNULL(i.InvoiceNumber, '') AS InvoiceNumber
            FROM [finance].PaymentLedger AS p
            LEFT JOIN [finance].Invoices AS i ON i.Id = p.InvoiceId
            WHERE p.Id = @Id
            """;
        PaymentResponse? row = await connection.QuerySingleOrDefaultAsync<PaymentResponse>(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        return row is null
            ? Result.Failure<PaymentResponse>(InvoiceErrors.PaymentNotFound)
            : row;
    }
}
