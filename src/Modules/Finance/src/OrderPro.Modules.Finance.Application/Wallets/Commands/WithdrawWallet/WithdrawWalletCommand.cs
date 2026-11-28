using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Wallets.Commands.DepositWallet;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.WithdrawWallet;

public sealed record WithdrawWalletCommand(
    Guid CustomerId,
    long AmountMinorUnits,
    string Description,
    string IdempotencyKey) : ICommand<WalletOperationResponse>;

internal sealed class WithdrawWalletCommandValidator : AbstractValidator<WithdrawWalletCommand>
{
    public WithdrawWalletCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.AmountMinorUnits).GreaterThan(0);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class WithdrawWalletCommandHandler(
    IWalletRepository wallets,
    IWalletLedgerRepository ledgers,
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
            request.IdempotencyKey.Trim(),
            WalletOperationType.Withdrawn,
            wallet => wallet.Debit(request.AmountMinorUnits),
            cancellationToken);
}
