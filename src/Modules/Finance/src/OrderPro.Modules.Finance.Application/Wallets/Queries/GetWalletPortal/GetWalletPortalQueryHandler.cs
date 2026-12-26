using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletPortal;

internal sealed class GetWalletPortalQueryHandler(
    ICustomerStoreAccessApi customers,
    IWalletRepository wallets,
    IWalletLedgerRepository ledgers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork,
    IDbConnectionFactory dbConnectionFactory) : IQueryHandler<GetWalletPortalQuery, WalletPortalResponse>
{
    public async Task<Result<WalletPortalResponse>> Handle(
        GetWalletPortalQuery request,
        CancellationToken cancellationToken)
    {
        if (!await customers.CanAccessFinancialScopeAsync(
                request.ActorId,
                request.CustomerId,
                cancellationToken))
        {
            return Result.Failure<WalletPortalResponse>(WalletErrors.WalletNotFound);
        }

        Result<Wallet> ensured = await WalletGetOrCreate.ExecuteAsync(
            wallets,
            ledgers,
            clock,
            unitOfWork,
            request.CustomerId,
            cancellationToken);

        if (ensured.IsFailure)
        {
            return Result.Failure<WalletPortalResponse>(ensured.Error);
        }

        Wallet wallet = ensured.Value;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        bool isCustomerAdmin = request.CustomerAdmin;

        string transactionSql =
            $"""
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
        var transactionParameters = new
        {
            WalletId = wallet.Id,
            request.ActorId,
            IsCustomerAdmin = isCustomerAdmin ? 1 : 0
        };

        List<WalletPortalTransactionResponse> transactions = (await connection.QueryAsync<WalletPortalTransactionResponse>(
            new CommandDefinition(transactionSql, transactionParameters, cancellationToken: cancellationToken))).AsList();

        string topUpSql =
            """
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
        var topUpRowsParameters = new
        {
            WalletId = wallet.Id,
            request.ActorId,
            IsCustomerAdmin = isCustomerAdmin ? 1 : 0
        };

        List<TopUpRow> topUpRows = (await connection.QueryAsync<TopUpRow>(
           new CommandDefinition(topUpSql, topUpRowsParameters, cancellationToken: cancellationToken))).AsList();

        var topUps = topUpRows
            .Select(x => new WalletTopUpResponse(
                x.Id,
                x.CustomerId,
                x.AmountMinorUnits,
                x.ReferenceNumber,
                x.ReceiptObjectKey,
                x.Status,
                x.ReviewedBy,
                x.ReviewedAtUtc,
                x.ReviewNote,
                Convert.ToBase64String(x.RowVersion),
                false))
            .ToList();

        return new WalletPortalResponse(wallet.Id, request.CustomerId, wallet.BalanceMinorUnits, wallet.IsActive, transactions, topUps);
    }

    private sealed record TopUpRow(
        Guid Id,
        Guid CustomerId,
        long AmountMinorUnits,
        string ReferenceNumber,
        string? ReceiptObjectKey,
        string Status,
        Guid? ReviewedBy,
        DateTime? ReviewedAtUtc,
        string ReviewNote,
        byte[] RowVersion);
}
