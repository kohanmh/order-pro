using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Wallets.Commands.DebitWallet;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.RefundWallet;

public sealed record RefundWalletCommand(
    Guid CustomerId,
    Guid OrderId,
    long AmountMinorUnits,
    string IdempotencyKey) : ICommand<WalletOperationResponse>;

internal sealed class RefundWalletCommandValidator : AbstractValidator<RefundWalletCommand>
{
    public RefundWalletCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.AmountMinorUnits).GreaterThan(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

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
