using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Wallets.Commands.DebitWallet;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.RefundWallet;

internal sealed class RefundWalletCommandHandler(
    IWalletCommandRepository wallets,
    IWalletLedgerCommandRepository ledgers,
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
            IdempotencyKey.Create(request.IdempotencyKey).Value,
            WalletOperationType.Refunded,
            cancellationToken);
}
