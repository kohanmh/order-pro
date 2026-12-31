using OrderPro.Modules.Finance.Domain.Invoices;

namespace OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoice;

internal sealed class GetInvoiceQueryHandler(
    IGetInvoiceReadRepository repository,
    IDateTimeProvider clock)
    : IQueryHandler<GetInvoiceQuery, InvoiceResponse>
{
    public async Task<Result<InvoiceResponse>> Handle(
        GetInvoiceQuery request,
        CancellationToken cancellationToken)
    {
        HeaderRow? row = await repository.FindAsync(new { request.Id }, cancellationToken);
        if (row is null)
        {
            return Result.Failure<InvoiceResponse>(InvoiceErrors.NotFound(request.Id));
        }

        IReadOnlyList<LineRow> lineRows = (await repository.ListAsync(new { request.Id }, cancellationToken)).ToList();

        IReadOnlyList<PaymentRow> paymentRows =
            (await repository.ListDetailsAsync(new { request.Id }, cancellationToken)).ToList();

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

    internal sealed record HeaderRow(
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

    internal sealed record LineRow(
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

    internal sealed record PaymentRow(
        Guid Id,
        Guid InvoiceId,
        Guid? ParentPaymentId,
        string Type,
        long AmountMinorUnits,
        string Method,
        string Reference,
        DateTime OccurredAtUtc);
}

internal interface IGetInvoiceReadRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<GetInvoiceQueryHandler.HeaderRow?> FindAsync(object parameters, CancellationToken cancellationToken);
    Task<IReadOnlyList<GetInvoiceQueryHandler.LineRow>> ListAsync(object parameters, CancellationToken cancellationToken);
    Task<IReadOnlyList<GetInvoiceQueryHandler.PaymentRow>> ListDetailsAsync(object parameters, CancellationToken cancellationToken);
}
