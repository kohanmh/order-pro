using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;
using OrderPro.Modules.Finance.Domain.Invoices;

namespace OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoices;

internal sealed class GetInvoicesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider clock)
    : IQueryHandler<GetInvoicesQuery, FinancePageResponse<InvoiceResponse>>
{
    public async Task<Result<FinancePageResponse<InvoiceResponse>>> Handle(
        GetInvoicesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        int limit = FinanceLimit.Clamp(request.Limit);
        Guid after = FinanceLimit.Cursor(request.Cursor);
        string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim();
        const string sql =
            """
            SELECT TOP (@Take)
                Id, InvoiceNumber, CustomerId, OrderId, Currency,
                TotalMinorUnits, PaidMinorUnits, CreditedMinorUnits, ReversedMinorUnits,
                Status, DocumentStatus, IssuedAtUtc, DueDate,
                CustomerNameSnapshot, StoreNameSnapshot, VendorNameSnapshot,
                VoidedBy, VoidedAtUtc, VoidReason, RowVersion
            FROM [finance].Invoices
            WHERE Id > @After
              AND (@CustomerId IS NULL OR CustomerId = @CustomerId)
              AND (@Status IS NULL OR Status = @Status)
            ORDER BY Id
            """;
        List<Row> rows = (await connection.QueryAsync<Row>(sql, new
        {
            Take = limit + 1,
            After = after,
            request.CustomerId,
            Status = status
        })).AsList();
        var today = DateOnly.FromDateTime(clock.UtcNow);
        var mapped = rows.Select(x => Map(x, today)).ToList();
        return FinancePage.Create(mapped, limit, x => x.Id);
    }

    private static InvoiceResponse Map(Row row, DateOnly today)
    {
        Result<InvoiceStatus> recomputed = InvoicePaymentStatusPolicy.Compute(
            row.TotalMinorUnits,
            row.PaidMinorUnits,
            row.ReversedMinorUnits,
            row.DueDate,
            today);
        string status = recomputed.IsSuccess
            ? InvoicePaymentStatusPolicy.WireName(recomputed.Value)
            : InvoicePaymentStatusPolicy.WireName(Enum.Parse<InvoiceStatus>(row.Status, true));

        return new InvoiceResponse(
            row.Id,
            row.InvoiceNumber,
            row.CustomerId,
            row.OrderId,
            row.Currency,
            row.TotalMinorUnits,
            row.PaidMinorUnits,
            row.CreditedMinorUnits,
            status,
            row.DocumentStatus,
            row.IssuedAtUtc,
            row.DueDate,
            row.CustomerNameSnapshot,
            row.StoreNameSnapshot,
            row.VendorNameSnapshot,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            row.VoidedBy,
            row.VoidedAtUtc,
            row.VoidReason ?? string.Empty,
            Convert.ToBase64String(row.RowVersion),
            [],
            []);
    }

    private sealed record Row(
        Guid Id,
        string InvoiceNumber,
        Guid CustomerId,
        Guid OrderId,
        string Currency,
        long TotalMinorUnits,
        long PaidMinorUnits,
        long CreditedMinorUnits,
        long ReversedMinorUnits,
        string Status,
        string DocumentStatus,
        DateTime IssuedAtUtc,
        DateOnly? DueDate,
        string CustomerNameSnapshot,
        string StoreNameSnapshot,
        string VendorNameSnapshot,
        Guid? VoidedBy,
        DateTime? VoidedAtUtc,
        string? VoidReason,
        byte[] RowVersion);
}
