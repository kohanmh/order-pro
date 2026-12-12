using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccounts;

internal sealed class GetCreditAccountsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCreditAccountsQuery, FinancePageResponse<CreditAccountResponse>>
{
    public async Task<Result<FinancePageResponse<CreditAccountResponse>>> Handle(
        GetCreditAccountsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int limit = FinanceLimit.Clamp(request.Limit);
        Guid after = FinanceLimit.Cursor(request.Cursor);

        string sql =
           $"""
            SELECT TOP (@Take) 
                [Id] AS {nameof(Row.Id)}, 
                [CustomerId] AS {nameof(Row.CustomerId)}, 
                [LimitMinorUnits] AS {nameof(Row.LimitMinorUnits)}, 
                [CommittedMinorUnits] AS {nameof(Row.CommittedMinorUnits)}, 
                [ReservedMinorUnits] AS {nameof(Row.ReservedMinorUnits)}
            FROM [finance].[CreditAccounts]
            WHERE [Id] > @After 
              AND (@CustomerId IS NULL OR [CustomerId] = @CustomerId)
            ORDER BY [Id];
            """;

        List<Row> rows = (await connection.QueryAsync<Row>(
            new CommandDefinition(sql, new { Take = limit + 1, After = after, request.CustomerId }, cancellationToken: cancellationToken))).AsList();

        return FinancePage.Create(rows.Select(Map).ToList(), limit, x => x.Id);
    }

    private static CreditAccountResponse Map(Row row) =>
        new(
            row.Id,
            row.CustomerId,
            row.LimitMinorUnits,
            row.CommittedMinorUnits,
            row.ReservedMinorUnits,
            row.LimitMinorUnits - row.CommittedMinorUnits - row.ReservedMinorUnits);

    private sealed record Row(
        Guid Id,
        Guid CustomerId,
        long LimitMinorUnits,
        long CommittedMinorUnits,
        long ReservedMinorUnits);
}
