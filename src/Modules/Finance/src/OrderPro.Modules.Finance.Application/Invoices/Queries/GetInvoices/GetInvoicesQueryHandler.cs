using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoices;

internal sealed class GetInvoicesQueryHandler(
    IGetInvoicesReadRepository repository,
    IDateTimeProvider clock)
    : IQueryHandler<GetInvoicesQuery, FinancePageResponse<InvoiceResponse>>
{
    public async Task<Result<FinancePageResponse<InvoiceResponse>>> Handle(
        GetInvoicesQuery request,
        CancellationToken cancellationToken)
    {
        int limit = FinanceLimit.Clamp(request.Limit);
        Guid after = FinanceLimit.Cursor(request.Cursor);
        string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim();
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        var rows = (await repository.ListAsync(new
        {
            Take = limit + 1,
            After = after,
            request.CustomerId,
            Status = status,
            request.IssuedFromUtc,
            request.IssuedToUtc,
            Search = search
        }, cancellationToken)).ToList();
        var today = DateOnly.FromDateTime(clock.UtcNow);
        var mapped = rows.Select(x => Map(x, today)).ToList();
        return FinancePage.Create(mapped, limit, x => x.Id);
    }

    private static InvoiceResponse Map(Row row, DateOnly today)
    {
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
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            null,
            null,
            string.Empty,
            Convert.ToBase64String(row.RowVersion),
            [],
            []);
    }

    internal sealed record Row(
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
        byte[] RowVersion);
}
internal interface IGetInvoicesReadRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<IReadOnlyList<GetInvoicesQueryHandler.Row>> ListAsync(object parameters, CancellationToken cancellationToken);
}
