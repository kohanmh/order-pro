using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletPortal;
using static OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletPortal.GetWalletPortalQueryHandler;

namespace OrderPro.Modules.Finance.Infrastructure.Wallets.Queries;

internal sealed class GetWalletPortalReadRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : IGetWalletPortalReadRepository
{
    public Task<IReadOnlyList<WalletPortalTransactionResponse>> ListAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                TOP (20)
                [Id] AS {nameof(WalletPortalTransactionResponse.Id)},
                [TransactionType] AS {nameof(WalletPortalTransactionResponse.Type)},
                [AmountMinorUnits] AS {nameof(WalletPortalTransactionResponse.AmountMinorUnits)},
                [BalanceAfterMinorUnits] AS {nameof(WalletPortalTransactionResponse.BalanceAfterMinorUnits)},
                [Description] AS {nameof(WalletPortalTransactionResponse.Description)},
                [CreatedAtUtc] AS {nameof(WalletPortalTransactionResponse.CreatedAtUtc)}
            FROM [finance].[WalletTransactions]
            WHERE [WalletId] = @WalletId
              AND (@IsCustomerAdmin = 1 OR [CreatedBy] = @ActorId)
            ORDER BY [CreatedAtUtc] DESC
            """;
        return executor.QueryAsync<WalletPortalTransactionResponse>(QueryConsistency.Strong, "finance.GetWalletPortal.List", sql, parameters, cancellationToken);
    }

    public Task<IReadOnlyList<GetWalletPortalQueryHandler.TopUpRow>> ListDetailsAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (10)
                [Id],
                [CustomerId],
                [AmountMinorUnits],
                [ReferenceNumber],
                [ReceiptObjectKey],
                [Status],
                [ReviewedBy],
                [ReviewedAtUtc],
                [ReviewNote],
                [RowVersion]
            FROM [finance].[WalletTopUpRequests]
            WHERE [WalletId] = @WalletId
              AND (@IsCustomerAdmin = 1 OR [RequestedBy] = @ActorId)
            ORDER BY [CreatedAtUtc] DESC
            """;
        return executor.QueryAsync<GetWalletPortalQueryHandler.TopUpRow>(QueryConsistency.Strong, "finance.GetWalletPortal.ListDetails", sql, parameters, cancellationToken);
    }
}
