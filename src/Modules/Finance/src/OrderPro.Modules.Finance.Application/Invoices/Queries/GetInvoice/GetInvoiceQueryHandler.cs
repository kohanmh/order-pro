using OrderPro.Modules.Finance.Domain.Invoices;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoice;

internal sealed class GetInvoiceQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider clock)
    : IQueryHandler<GetInvoiceQuery, InvoiceResponse>
{
    public async Task<Result<InvoiceResponse>> Handle(
        GetInvoiceQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                Id, InvoiceNumber, CustomerId, OrderId, Currency,
                TotalMinorUnits, PaidMinorUnits, CreditedMinorUnits, ReversedMinorUnits,
                Status, DocumentStatus, IssuedAtUtc, DueDate,
                CustomerNameSnapshot, StoreNameSnapshot, VendorNameSnapshot,
                CustomerNationalCodeSnapshot, CustomerEconomicCodeSnapshot,
                CustomerAddressSnapshot, CustomerPostalCodeSnapshot, StoreAddressSnapshot,
                RowVersion
            FROM [finance].Invoices
            WHERE Id = @Id
            """;
        HeaderRow? row = await connection.QuerySingleOrDefaultAsync<HeaderRow>(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<InvoiceResponse>(InvoiceErrors.NotFound(request.Id));
        }

        const string lineSql =
            """
            SELECT
                Id, ProductId, SourceOrderItemId, Quantity, UnitPriceMinorUnits,
                DiscountMinorUnits, TaxPercent, TaxMinorUnits,
                ProductNameSnapshot, ProductSkuSnapshot, UnitSnapshot, VendorNameSnapshot
            FROM [finance].InvoiceLines
            WHERE InvoiceId = @Id
            ORDER BY Id
            """;
        IReadOnlyList<LineRow> lineRows = (await connection.QueryAsync<LineRow>(new CommandDefinition(lineSql, new { request.Id }, cancellationToken: cancellationToken))).AsList();

        const string paymentSql =
            """
            SELECT Id, InvoiceId, ParentPaymentId, Type, AmountMinorUnits, Method, Reference, OccurredAtUtc
            FROM [finance].PaymentLedger
            WHERE InvoiceId = @Id
              AND Type IN (N'Payment', N'Reversal')
            ORDER BY OccurredAtUtc, Id
            """;
        IReadOnlyList<PaymentRow> paymentRows =
            (await connection.QueryAsync<PaymentRow>(new CommandDefinition(paymentSql, new { request.Id }, cancellationToken: cancellationToken))).AsList();

        var today = DateOnly.FromDateTime(clock.UtcNow);
        DateOnly? dueDate = row.DueDate is DateTime due ? DateOnly.FromDateTime(due) : null;
        Result<InvoiceStatus> recomputed = InvoicePaymentStatusPolicy.Compute(
            row.TotalMinorUnits,
            row.PaidMinorUnits,
            row.ReversedMinorUnits,
            dueDate,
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
            dueDate,
            row.CustomerNameSnapshot,
            row.StoreNameSnapshot,
            row.VendorNameSnapshot,
            row.CustomerNationalCodeSnapshot,
            row.CustomerEconomicCodeSnapshot,
            row.CustomerAddressSnapshot,
            row.CustomerPostalCodeSnapshot,
            row.StoreAddressSnapshot,
            null,
            null,
            string.Empty,
            Convert.ToBase64String(row.RowVersion),
            [.. lineRows.Select(x => new InvoiceLineResponse(
                x.Id,
                x.ProductId,
                x.SourceOrderItemId,
                x.Quantity,
                x.UnitPriceMinorUnits,
                x.DiscountMinorUnits,
                x.TaxPercent,
                x.TaxMinorUnits,
                x.Quantity * x.UnitPriceMinorUnits - x.DiscountMinorUnits + x.TaxMinorUnits,
                x.ProductNameSnapshot,
                x.ProductSkuSnapshot,
                x.UnitSnapshot,
                x.VendorNameSnapshot))],
            [.. paymentRows.Select(x => new PaymentResponse(
                x.Id,
                x.InvoiceId,
                x.ParentPaymentId,
                x.Type,
                x.AmountMinorUnits,
                x.Method,
                x.Reference,
                x.OccurredAtUtc))]);
    }

    private sealed record HeaderRow(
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
        DateTime? DueDate,
        string CustomerNameSnapshot,
        string StoreNameSnapshot,
        string VendorNameSnapshot,
        string CustomerNationalCodeSnapshot,
        string CustomerEconomicCodeSnapshot,
        string CustomerAddressSnapshot,
        string CustomerPostalCodeSnapshot,
        string StoreAddressSnapshot,
        byte[] RowVersion);

    private sealed record LineRow(
        Guid Id,
        Guid ProductId,
        Guid? SourceOrderItemId,
        int Quantity,
        long UnitPriceMinorUnits,
        long DiscountMinorUnits,
        decimal TaxPercent,
        long TaxMinorUnits,
        string ProductNameSnapshot,
        string ProductSkuSnapshot,
        string UnitSnapshot,
        string VendorNameSnapshot);

    private sealed record PaymentRow(
        Guid Id,
        Guid InvoiceId,
        Guid? ParentPaymentId,
        string Type,
        long AmountMinorUnits,
        string Method,
        string Reference,
        DateTime OccurredAtUtc);
}
