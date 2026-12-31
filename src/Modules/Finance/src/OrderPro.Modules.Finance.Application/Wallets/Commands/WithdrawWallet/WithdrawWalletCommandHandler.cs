using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Wallets.Commands.DepositWallet;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.WithdrawWallet;

internal sealed class WithdrawWalletCommandHandler(
    IWalletCommandRepository wallets,
    IWalletLedgerCommandRepository ledgers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<WithdrawWalletCommand, WalletOperationResponse>
{
    public Task<Result<WalletOperationResponse>> Handle(
        WithdrawWalletCommand request,
        CancellationToken cancellationToken) =>
        AdminWalletMutation.Apply(
            wallets,
            ledgers,
            clock,
            unitOfWork,
            request.CustomerId,
            request.AmountMinorUnits,
            IdempotencyKey.Create(request.IdempotencyKey).Value,
            WalletOperationType.Withdrawn,
            wallet => wallet.Debit(request.AmountMinorUnits),
            cancellationToken);
}
