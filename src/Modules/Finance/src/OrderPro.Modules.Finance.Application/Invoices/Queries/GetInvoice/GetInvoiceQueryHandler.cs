using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Domain.Invoices;

namespace OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoice;

internal sealed class GetInvoiceQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetInvoiceQuery, InvoiceResponse>
{
    public async Task<Result<InvoiceResponse>> Handle(
        GetInvoiceQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT Id, InvoiceNumber, CustomerId, OrderId, Currency, TotalMinorUnits, PaidMinorUnits, Status, IssuedAtUtc
            FROM [finance].Invoices
            WHERE Id = @Id
            """;
        Row? row = await connection.QuerySingleOrDefaultAsync<Row>(sql, new { request.Id });
        if (row is null)
        {
            return Result.Failure<InvoiceResponse>(InvoiceErrors.NotFound(request.Id));
        }

        InvoiceStatus parsed = Enum.Parse<InvoiceStatus>(row.Status, true);
        return new InvoiceResponse(
            row.Id,
            row.InvoiceNumber,
            row.CustomerId,
            row.OrderId,
            row.Currency,
            row.TotalMinorUnits,
            row.PaidMinorUnits,
            InvoicePaymentStatusPolicy.WireName(parsed),
            row.IssuedAtUtc);
    }

    private sealed record Row(
        Guid Id,
        string InvoiceNumber,
        Guid CustomerId,
        Guid OrderId,
        string Currency,
        long TotalMinorUnits,
        long PaidMinorUnits,
        string Status,
        DateTime IssuedAtUtc);
}
