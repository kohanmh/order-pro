using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Wallets.Commands.DebitWallet;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.RefundWallet;

internal sealed class RefundWalletCommandHandler(
    IWalletRepository wallets,
    IWalletLedgerRepository ledgers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<RefundWalletCommand, WalletOperationResponse>
{
    public Task<Result<WalletOperationResponse>> Handle(
        RefundWalletCommand request,
        CancellationToken cancellationToken) =>
        ApplyWalletMutation.Apply(
            wallets,
            ledgers,
            clock,
            unitOfWork,
            request.CustomerId,
            request.OrderId,
            request.AmountMinorUnits,
            request.IdempotencyKey.Trim(),
            WalletOperationType.Refunded,
            cancellationToken);
}
