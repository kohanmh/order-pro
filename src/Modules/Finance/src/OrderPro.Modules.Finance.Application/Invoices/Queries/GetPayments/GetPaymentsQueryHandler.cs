using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Invoices.Queries.GetPayments;

internal sealed class GetPaymentsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetPaymentsQuery, FinancePageResponse<PaymentResponse>>
{
    public async Task<Result<FinancePageResponse<PaymentResponse>>> Handle(
        GetPaymentsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        int limit = FinanceLimit.Clamp(request.Limit);
        Guid after = FinanceLimit.Cursor(request.Cursor);
        string? type = string.IsNullOrWhiteSpace(request.Type) ? null : request.Type.Trim();
        const string sql =
            """
            SELECT TOP (@Take) Id, InvoiceId, ParentPaymentId, Type, AmountMinorUnits, Method, Reference, OccurredAtUtc
            FROM [finance].PaymentLedger
            WHERE Id > @After
              AND (@InvoiceId IS NULL OR InvoiceId = @InvoiceId)
              AND (@Type IS NULL OR Type = @Type)
            ORDER BY Id
            """;
        List<PaymentResponse> rows = (await connection.QueryAsync<PaymentResponse>(sql, new
        {
            Take = limit + 1,
            After = after,
            request.InvoiceId,
            Type = type
        })).AsList();
        return FinancePage.Create(rows, limit, x => x.Id);
    }
}
