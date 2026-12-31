using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWallets;
using static OrderPro.Modules.Finance.Application.Wallets.Queries.GetWallets.GetWalletsQueryHandler;

namespace OrderPro.Modules.Finance.Infrastructure.Wallets.Queries;

internal sealed class GetWalletsReadRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : IGetWalletsReadRepository
{
    private const string BaseSql = """
        FROM [finance].Wallets AS w
        WHERE
            (@CustomerId IS NULL OR w.[CustomerId] = @CustomerId)
            AND (
                @Search IS NULL
                OR CONVERT(nvarchar(36), w.[CustomerId]) LIKE N'%' + @Search + N'%'
                OR CONVERT(nvarchar(36), w.[Id]) LIKE N'%' + @Search + N'%'
                OR (@HasCustomerMatch = 1 AND w.[CustomerId] IN @CustomerIds)
            )
        """;

    public Task<int> CountAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"SELECT COUNT(*) {BaseSql};";
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "finance.GetWallets.Count", sql, parameters, cancellationToken);
    }

    public Task<IReadOnlyList<GetWalletsQueryHandler.WalletRow>> ListAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                w.[Id] AS {nameof(WalletRow.Id)},
                w.[CustomerId] AS {nameof(WalletRow.CustomerId)},
                w.[BalanceMinorUnits] AS {nameof(WalletRow.BalanceMinorUnits)},
                w.[IsActive] AS {nameof(WalletRow.IsActive)}
            {BaseSql}
            ORDER BY w.[Id]
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        return executor.QueryAsync<GetWalletsQueryHandler.WalletRow>(QueryConsistency.Strong, "finance.GetWallets.List", sql, parameters, cancellationToken);
    }
}
