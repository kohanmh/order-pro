using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.DepositWallet;

public sealed record DepositWalletCommand(
    Guid CustomerId,
    long AmountMinorUnits,
    string Description,
    string IdempotencyKey) : ICommand<WalletOperationResponse>;

internal sealed class DepositWalletCommandValidator : AbstractValidator<DepositWalletCommand>
{
    public DepositWalletCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.AmountMinorUnits).GreaterThan(0);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class DepositWalletCommandHandler(
    IWalletRepository wallets,
    IWalletLedgerRepository ledgers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<DepositWalletCommand, WalletOperationResponse>
{
    public async Task<Result<WalletOperationResponse>> Handle(
        DepositWalletCommand request,
        CancellationToken cancellationToken) =>
        await AdminWalletMutation.Apply(
            wallets,
            ledgers,
            clock,
            unitOfWork,
            request.CustomerId,
            request.AmountMinorUnits,
            request.IdempotencyKey.Trim(),
            WalletOperationType.Deposited,
            wallet => wallet.Deposit(request.AmountMinorUnits),
            cancellationToken);
}

internal static class AdminWalletMutation
{
    public static async Task<Result<WalletOperationResponse>> Apply(
        IWalletRepository wallets,
        IWalletLedgerRepository ledgers,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        Guid customerId,
        long amount,
        string key,
        WalletOperationType operation,
        Func<Wallet, Result> mutate,
        CancellationToken cancellationToken)
    {
        WalletLedger? existing = await ledgers.GetByIdempotencyKeyAsync(key, cancellationToken);
        Wallet? wallet = await wallets.GetByCustomerIdAsync(customerId, cancellationToken);

        if (existing is not null)
        {
            return existing.Operation == operation
                && existing.CustomerId == customerId
                && existing.AmountMinorUnits == amount
                && wallet is not null
                ? WalletMappings.Operation(wallet, Guid.Empty, existing.Operation, true)
                : Result.Failure<WalletOperationResponse>(WalletErrors.IdempotencyConflict);
        }

        if (wallet is null)
        {
            return Result.Failure<WalletOperationResponse>(WalletErrors.WalletNotFound);
        }

        Result mutation = mutate(wallet);
        if (mutation.IsFailure)
        {
            return Result.Failure<WalletOperationResponse>(mutation.Error);
        }

        Result<WalletLedger> ledger = WalletLedger.Record(
            customerId,
            Guid.Empty,
            operation,
            amount,
            key,
            clock.UtcNow);
        if (ledger.IsFailure)
        {
            return Result.Failure<WalletOperationResponse>(ledger.Error);
        }

        ledgers.Insert(ledger.Value);
        Result save = await unitOfWork.SaveAsync(
            WalletErrors.WriteConflict,
            WalletErrors.WriteConflict,
            cancellationToken);
        return save.IsFailure
            ? Result.Failure<WalletOperationResponse>(save.Error)
            : WalletMappings.Operation(wallet, Guid.Empty, ledger.Value.Operation, false);
    }
}
