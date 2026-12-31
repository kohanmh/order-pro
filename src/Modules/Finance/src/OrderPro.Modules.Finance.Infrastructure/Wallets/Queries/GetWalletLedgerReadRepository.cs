using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletLedger;

namespace OrderPro.Modules.Finance.Infrastructure.Wallets.Queries;

internal sealed class GetWalletLedgerReadRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : IGetWalletLedgerReadRepository
{
    private const string BaseSql = """
        FROM [finance].WalletLedger
        WHERE (@CustomerId IS NULL OR CustomerId = @CustomerId)
          AND (
                @Search IS NULL
                OR Operation LIKE N'%' + @Search + N'%'
                OR CONVERT(nvarchar(36), Id) LIKE N'%' + @Search + N'%'
                OR CONVERT(nvarchar(36), CustomerId) LIKE N'%' + @Search + N'%'
                OR CONVERT(nvarchar(36), OrderId) LIKE N'%' + @Search + N'%'
              )
        """;

    public Task<int> CountAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"SELECT COUNT(*) {BaseSql};";
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "finance.GetWalletLedger.Count", sql, parameters, cancellationToken);
    }

    public Task<IReadOnlyList<WalletLedgerResponse>> ListAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                Id AS {nameof(WalletLedgerResponse.Id)},
                CustomerId AS {nameof(WalletLedgerResponse.CustomerId)},
                OrderId AS {nameof(WalletLedgerResponse.OrderId)},
                Operation AS {nameof(WalletLedgerResponse.Operation)},
                AmountMinorUnits AS {nameof(WalletLedgerResponse.AmountMinorUnits)},
                OccurredAtUtc AS {nameof(WalletLedgerResponse.OccurredAtUtc)}
            {BaseSql}
            ORDER BY OccurredAtUtc DESC, Id DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        return executor.QueryAsync<WalletLedgerResponse>(QueryConsistency.Strong, "finance.GetWalletLedger.List", sql, parameters, cancellationToken);
    }
}
