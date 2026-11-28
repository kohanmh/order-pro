using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.OpenWallet;

public sealed record OpenWalletCommand(
    Guid CustomerId,
    long OpeningBalanceMinorUnits,
    string IdempotencyKey) : ICommand<WalletOperationResponse>;

internal sealed class OpenWalletCommandValidator : AbstractValidator<OpenWalletCommand>
{
    public OpenWalletCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.OpeningBalanceMinorUnits).GreaterThanOrEqualTo(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class OpenWalletCommandHandler(
    IWalletRepository wallets,
    IWalletLedgerRepository ledgers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<OpenWalletCommand, WalletOperationResponse>
{
    public async Task<Result<WalletOperationResponse>> Handle(
        OpenWalletCommand request,
        CancellationToken cancellationToken)
    {
        string key = request.IdempotencyKey.Trim();
        WalletLedger? existing = await ledgers.GetByIdempotencyKeyAsync(key, cancellationToken);
        Wallet? wallet = await wallets.GetByCustomerIdAsync(request.CustomerId, cancellationToken);

        if (existing is not null)
        {
            return existing.Operation == WalletOperationType.WalletOpened
                && existing.CustomerId == request.CustomerId
                && existing.AmountMinorUnits == request.OpeningBalanceMinorUnits
                && wallet is not null
                ? WalletMappings.Operation(wallet, Guid.Empty, existing.Operation, true)
                : Result.Failure<WalletOperationResponse>(WalletErrors.IdempotencyConflict);
        }

        if (wallet is not null)
        {
            return Result.Failure<WalletOperationResponse>(WalletErrors.AlreadyExists);
        }

        Result<Wallet> opened = Wallet.Open(request.CustomerId, request.OpeningBalanceMinorUnits);
        if (opened.IsFailure)
        {
            return Result.Failure<WalletOperationResponse>(opened.Error);
        }

        wallet = opened.Value;
        Result<WalletLedger> ledger = WalletLedger.Record(
            request.CustomerId,
            Guid.Empty,
            WalletOperationType.WalletOpened,
            request.OpeningBalanceMinorUnits,
            key,
            clock.UtcNow);
        if (ledger.IsFailure)
        {
            return Result.Failure<WalletOperationResponse>(ledger.Error);
        }

        wallets.Insert(wallet);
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
