using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditReservations;

internal sealed class GetCreditReservationsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCreditReservationsQuery, FinancePageResponse<CreditReservationResponse>>
{
    public async Task<Result<FinancePageResponse<CreditReservationResponse>>> Handle(
        GetCreditReservationsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int limit = FinanceLimit.Clamp(request.Limit);
        Guid after = FinanceLimit.Cursor(request.Cursor);
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        string sql =
            $"""
            SELECT TOP (@Take)
                [Id] AS {nameof(Row.Id)},
                [AccountId] AS {nameof(Row.AccountId)},
                [OrderId] AS {nameof(Row.OrderId)},
                [AmountMinorUnits] AS {nameof(Row.AmountMinorUnits)},
                [Status] AS {nameof(Row.Status)}
            FROM [finance].[CreditReservations]
            WHERE [Id] > @After
              AND (@AccountId IS NULL OR [AccountId] = @AccountId)
              AND (@Status IS NULL OR [Status] = @Status)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), [Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [AccountId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [OrderId]) LIKE N'%' + @Search + N'%'
                    OR ISNULL([Status], N'') LIKE N'%' + @Search + N'%'
                  )
            ORDER BY [Id];
            """;
        List<Row> rows = (await connection.QueryAsync<Row>(new CommandDefinition(sql, new
        {
            Take = limit + 1,
            After = after,
            request.AccountId,
            Status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim(),
            Search = search
        }, cancellationToken: cancellationToken))).AsList();
        return FinancePage.Create(
            rows.Select(x => new CreditReservationResponse(x.Id, x.AccountId, x.OrderId, x.AmountMinorUnits, x.Status)).ToList(),
            limit,
            x => x.Id);
    }

    private sealed record Row(Guid Id, Guid AccountId, Guid OrderId, long AmountMinorUnits, string Status);
}
