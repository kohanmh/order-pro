using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.DebitWallet;

internal sealed class DebitWalletCommandHandler(
    IWalletCommandRepository wallets,
    IWalletLedgerCommandRepository ledgers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<DebitWalletCommand, WalletOperationResponse>
{
    public async Task<Result<WalletOperationResponse>> Handle(
        DebitWalletCommand request,
        CancellationToken cancellationToken) =>
        await ApplyWalletMutation.Apply(
            wallets,
            ledgers,
            clock,
            unitOfWork,
            request.CustomerId,
            request.OrderId,
            request.AmountMinorUnits,
            IdempotencyKey.Create(request.IdempotencyKey).Value,
            WalletOperationType.Debited,
            cancellationToken);
}
internal static class ApplyWalletMutation
{
    public static async Task<Result<WalletOperationResponse>> Apply(
        IWalletCommandRepository wallets,
        IWalletLedgerCommandRepository ledgers,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        Guid customerId,
        Guid orderId,
        long amount,
        string key,
        WalletOperationType operation,
        CancellationToken cancellationToken)
    {
        WalletLedger? existing = await ledgers.GetByIdempotencyKeyAsync(key, cancellationToken);
        Wallet? wallet = await wallets.GetByCustomerIdAsync(customerId, cancellationToken);

        if (existing is not null)
        {
            return existing.Operation == operation
                && existing.CustomerId == customerId
                && existing.OrderId == orderId
                && existing.AmountMinorUnits == amount
                && wallet is not null
                ? WalletMappings.Operation(wallet, orderId, existing.Operation, true)
                : Result.Failure<WalletOperationResponse>(WalletErrors.IdempotencyConflict);
        }

        if (wallet is null)
        {
            return Result.Failure<WalletOperationResponse>(WalletErrors.WalletNotFound);
        }

        Result mutation = operation switch
        {
            WalletOperationType.Debited => wallet.Debit(amount),
            WalletOperationType.Refunded => wallet.Refund(amount),
            _ => Result.Failure(WalletErrors.InvalidAmount)
        };
        if (mutation.IsFailure)
        {
            return Result.Failure<WalletOperationResponse>(mutation.Error);
        }

        Result<WalletLedger> ledger = WalletLedger.Record(
            customerId,
            orderId,
            operation,
            amount,
            key,
            clock.UtcNow);
        if (ledger.IsFailure)
        {
            return Result.Failure<WalletOperationResponse>(ledger.Error);
        }

        ledgers.Add(ledger.Value);
        Result save = await unitOfWork.SaveAsync(
            WalletErrors.WriteConflict,
            WalletErrors.WriteConflict,
            cancellationToken);
        return save.IsFailure
            ? Result.Failure<WalletOperationResponse>(save.Error)
            : WalletMappings.Operation(wallet, orderId, ledger.Value.Operation, false);
    }
}