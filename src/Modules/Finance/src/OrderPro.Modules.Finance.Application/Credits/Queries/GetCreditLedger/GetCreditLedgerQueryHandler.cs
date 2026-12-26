using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditLedger;

internal sealed class GetCreditLedgerQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCreditLedgerQuery, FinancePageResponse<CreditLedgerResponse>>
{
    public async Task<Result<FinancePageResponse<CreditLedgerResponse>>> Handle(
        GetCreditLedgerQuery request,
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
                [Id] AS {nameof(CreditLedgerResponse.Id)}, 
                [CustomerId] AS {nameof(CreditLedgerResponse.CustomerId)}, 
                [ReservationId] AS {nameof(CreditLedgerResponse.ReservationId)}, 
                [OrderId] AS {nameof(CreditLedgerResponse.OrderId)}, 
                [Operation] AS {nameof(CreditLedgerResponse.Operation)}, 
                [AmountMinorUnits] AS {nameof(CreditLedgerResponse.AmountMinorUnits)}, 
                [OccurredAtUtc] AS {nameof(CreditLedgerResponse.OccurredAtUtc)}
            FROM [finance].[CreditLedger]
            WHERE [Id] > @After 
              AND (@CustomerId IS NULL OR [CustomerId] = @CustomerId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), [Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [CustomerId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [ReservationId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [OrderId]) LIKE N'%' + @Search + N'%'
                    OR ISNULL([Operation], N'') LIKE N'%' + @Search + N'%'
                  )
            ORDER BY [Id];
            """;
        List<CreditLedgerResponse> rows = (await connection.QueryAsync<CreditLedgerResponse>(new CommandDefinition(sql, new
        {
            Take = limit + 1,
            After = after,
            request.CustomerId,
            Search = search
        }, cancellationToken: cancellationToken))).AsList();
        return FinancePage.Create(rows, limit, x => x.Id);
    }
}
