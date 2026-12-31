using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletById;

namespace OrderPro.Modules.Finance.Infrastructure.Wallets.Queries;

internal sealed class GetWalletByIdReadRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : IGetWalletByIdReadRepository
{
    public Task<WalletResponse?> FindAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                [Id] AS {nameof(WalletResponse.Id)},
                [CustomerId] AS {nameof(WalletResponse.CustomerId)},
                [BalanceMinorUnits] AS {nameof(WalletResponse.BalanceMinorUnits)},
                [IsActive] AS {nameof(WalletResponse.IsActive)}
            FROM [finance].Wallets
            WHERE [Id] = @Id
            """;
        return executor.QuerySingleOrDefaultAsync<WalletResponse>(QueryConsistency.Strong, "finance.GetWalletById.Find", sql, parameters, cancellationToken);
    }
}
