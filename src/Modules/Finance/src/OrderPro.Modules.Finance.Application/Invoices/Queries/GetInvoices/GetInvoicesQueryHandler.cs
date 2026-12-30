using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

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
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int limit = FinanceLimit.Clamp(request.Limit);
        Guid after = FinanceLimit.Cursor(request.Cursor);
        string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim();
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        string sql =
            $"""
            SELECT TOP (@Take)
                [Id] AS {nameof(Row.Id)},
                [InvoiceNumber] AS {nameof(Row.InvoiceNumber)},
                [CustomerId] AS {nameof(Row.CustomerId)},
                [OrderId] AS {nameof(Row.OrderId)},
                [Currency] AS {nameof(Row.Currency)},
                [TotalMinorUnits] AS {nameof(Row.TotalMinorUnits)},
                [PaidMinorUnits] AS {nameof(Row.PaidMinorUnits)},
                [CreditedMinorUnits] AS {nameof(Row.CreditedMinorUnits)},
                [ReversedMinorUnits] AS {nameof(Row.ReversedMinorUnits)},
                [Status] AS {nameof(Row.Status)},
                [DocumentStatus] AS {nameof(Row.DocumentStatus)},
                [IssuedAtUtc] AS {nameof(Row.IssuedAtUtc)},
                [DueDate] AS {nameof(Row.DueDate)},
                [CustomerNameSnapshot] AS {nameof(Row.CustomerNameSnapshot)},
                [StoreNameSnapshot] AS {nameof(Row.StoreNameSnapshot)},
                [VendorNameSnapshot] AS {nameof(Row.VendorNameSnapshot)},
                [RowVersion] AS {nameof(Row.RowVersion)}
            FROM [finance].[Invoices]
            WHERE [Id] > @After
              AND (@CustomerId IS NULL OR [CustomerId] = @CustomerId)
              AND (@Status IS NULL OR [Status] = @Status)
              AND (@IssuedFromUtc IS NULL OR [IssuedAtUtc] >= @IssuedFromUtc)
              AND (@IssuedToUtc IS NULL OR [IssuedAtUtc] <= @IssuedToUtc)
              AND (
                    @Search IS NULL
                    OR [InvoiceNumber] LIKE N'%' + @Search + N'%'
                    OR [CustomerNameSnapshot] LIKE N'%' + @Search + N'%'
                    OR [StoreNameSnapshot] LIKE N'%' + @Search + N'%'
                    OR [VendorNameSnapshot] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [OrderId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [CustomerId]) LIKE N'%' + @Search + N'%'
                  )
            ORDER BY [Id]
            """;
        List<Row> rows = (await connection.QueryAsync<Row>(new CommandDefinition(sql, new
        {
            Take = limit + 1,
            After = after,
            request.CustomerId,
            Status = status,
            request.IssuedFromUtc,
            request.IssuedToUtc,
            Search = search
        }, cancellationToken: cancellationToken))).AsList();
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
        DateTime? DueDate,
        string CustomerNameSnapshot,
        string StoreNameSnapshot,
        string VendorNameSnapshot,
        byte[] RowVersion);
}
