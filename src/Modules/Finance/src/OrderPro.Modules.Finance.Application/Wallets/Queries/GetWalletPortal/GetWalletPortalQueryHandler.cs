using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using System.Data.Common;

using Dapper;

using OrderPro.BuildingBlocks.Application.Clock;

using OrderPro.BuildingBlocks.Application.Data;

using OrderPro.BuildingBlocks.Application.Messaging;

using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.Finance.Application.Abstractions.Customers;

using OrderPro.Modules.Finance.Application.Abstractions.Data;




namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletPortal;



internal sealed class GetWalletPortalQueryHandler(

    ICustomerFinancialAccessClient access,

    IWalletRepository wallets,

    IWalletLedgerRepository ledgers,

    IDateTimeProvider clock,

    IUnitOfWork unitOfWork,

    IDbConnectionFactory dbConnectionFactory)

    : IQueryHandler<GetWalletPortalQuery, WalletPortalResponse>

{

    public async Task<Result<WalletPortalResponse>> Handle(

        GetWalletPortalQuery request,

        CancellationToken cancellationToken)

    {

        if (!await access.CanAccessAsync(request.CustomerId, request.AccessToken, cancellationToken))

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



        List<WalletPortalTransactionResponse> transactions = request.CustomerAdmin

            ? (await connection.QueryAsync<WalletPortalTransactionResponse>(new CommandDefinition(

                """

                SELECT TOP (20) Id, TransactionType AS Type, AmountMinorUnits, BalanceAfterMinorUnits, Description, CreatedAtUtc

                FROM [finance].WalletTransactions

                WHERE WalletId = @WalletId

                ORDER BY CreatedAtUtc DESC

                """,

                new { WalletId = wallet.Id }, cancellationToken: cancellationToken))).AsList()

            : (await connection.QueryAsync<WalletPortalTransactionResponse>(new CommandDefinition(

                """

                SELECT TOP (20) Id, TransactionType AS Type, AmountMinorUnits, BalanceAfterMinorUnits, Description, CreatedAtUtc

                FROM [finance].WalletTransactions

                WHERE WalletId = @WalletId AND CreatedBy = @ActorId

                ORDER BY CreatedAtUtc DESC

                """,

                new { WalletId = wallet.Id, request.ActorId }, cancellationToken: cancellationToken))).AsList();



        List<TopUpRow> topUpRows = request.CustomerAdmin

            ? (await connection.QueryAsync<TopUpRow>(new CommandDefinition(

                """

                SELECT TOP (10)

                    Id, CustomerId, AmountMinorUnits, ReferenceNumber, ReceiptObjectKey, Status,

                    ReviewedBy, ReviewedAtUtc, ReviewNote, RowVersion

                FROM [finance].WalletTopUpRequests

                WHERE WalletId = @WalletId

                ORDER BY CreatedAtUtc DESC

                """,

                new { WalletId = wallet.Id }, cancellationToken: cancellationToken))).AsList()

            : (await connection.QueryAsync<TopUpRow>(new CommandDefinition(

                """

                SELECT TOP (10)

                    Id, CustomerId, AmountMinorUnits, ReferenceNumber, ReceiptObjectKey, Status,

                    ReviewedBy, ReviewedAtUtc, ReviewNote, RowVersion

                FROM [finance].WalletTopUpRequests

                WHERE WalletId = @WalletId AND RequestedBy = @ActorId

                ORDER BY CreatedAtUtc DESC

                """,

                new { WalletId = wallet.Id, request.ActorId }, cancellationToken: cancellationToken))).AsList();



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



        return new WalletPortalResponse(

            wallet.Id,

            request.CustomerId,

            wallet.BalanceMinorUnits,

            wallet.IsActive,

            transactions,

            topUps);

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


