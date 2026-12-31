using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.Credits;
using OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccounts;
using static OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccounts.GetCreditAccountsQueryHandler;

namespace OrderPro.Modules.Finance.Infrastructure.Credits.Queries;

internal sealed class GetCreditAccountsReadRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : IGetCreditAccountsReadRepository
{
    public Task<IReadOnlyList<GetCreditAccountsQueryHandler.Row>> ListAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT TOP (@Take)
                [Id] AS {nameof(Row.Id)},
                [CustomerId] AS {nameof(Row.CustomerId)},
                [LimitMinorUnits] AS {nameof(Row.LimitMinorUnits)},
                [CommittedMinorUnits] AS {nameof(Row.CommittedMinorUnits)},
                [ReservedMinorUnits] AS {nameof(Row.ReservedMinorUnits)}
            FROM [finance].[CreditAccounts]
            WHERE [Id] > @After
              AND (@CustomerId IS NULL OR [CustomerId] = @CustomerId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), [Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [CustomerId]) LIKE N'%' + @Search + N'%'
                    OR (@HasCustomerMatch = 1 AND [CustomerId] IN @CustomerIds)
                  )
            ORDER BY [Id];
            """;
        return executor.QueryAsync<GetCreditAccountsQueryHandler.Row>(QueryConsistency.Strong, "finance.GetCreditAccounts.List", sql, parameters, cancellationToken);
    }
}
