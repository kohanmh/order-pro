using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletPortal;

internal sealed class GetWalletPortalQueryHandler(
    ICustomerStoreAccessApi customers,
    IWalletCommandRepository wallets,
    IWalletLedgerCommandRepository ledgers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork,
    IGetWalletPortalReadRepository repository) : IQueryHandler<GetWalletPortalQuery, WalletPortalResponse>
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

        bool isCustomerAdmin = request.CustomerAdmin;

        var transactionParameters = new
        {
            WalletId = wallet.Id,
            request.ActorId,
            IsCustomerAdmin = isCustomerAdmin ? 1 : 0
        };

        var transactions = (await repository.ListAsync(transactionParameters, cancellationToken)).ToList();

        var topUpRowsParameters = new
        {
            WalletId = wallet.Id,
            request.ActorId,
            IsCustomerAdmin = isCustomerAdmin ? 1 : 0
        };

        var topUpRows = (await repository.ListDetailsAsync(topUpRowsParameters, cancellationToken)).ToList();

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

    internal sealed record TopUpRow(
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

internal interface IGetWalletPortalReadRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<IReadOnlyList<WalletPortalTransactionResponse>> ListAsync(object parameters, CancellationToken cancellationToken);
    Task<IReadOnlyList<GetWalletPortalQueryHandler.TopUpRow>> ListDetailsAsync(object parameters, CancellationToken cancellationToken);
}
