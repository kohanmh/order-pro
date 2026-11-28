using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using FluentValidation;
using MediatR;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Customers;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Wallets.Commands.SubmitWalletTopUp;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.SubmitPortalWalletTopUp;

public sealed record SubmitPortalWalletTopUpCommand(
    Guid ActorId,
    string AccessToken,
    Guid CustomerId,
    long AmountMinorUnits,
    string ReferenceNumber,
    string? ReceiptObjectKey,
    string Note,
    string IdempotencyKey) : ICommand<WalletTopUpResponse>;

internal sealed class SubmitPortalWalletTopUpCommandValidator : AbstractValidator<SubmitPortalWalletTopUpCommand>
{
    public SubmitPortalWalletTopUpCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.AmountMinorUnits).GreaterThan(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class SubmitPortalWalletTopUpCommandHandler(
    ICustomerFinancialAccessClient access,
    IWalletRepository wallets,
    IWalletLedgerRepository ledgers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork,
    ISender sender)
    : ICommandHandler<SubmitPortalWalletTopUpCommand, WalletTopUpResponse>
{
    public async Task<Result<WalletTopUpResponse>> Handle(
        SubmitPortalWalletTopUpCommand request,
        CancellationToken cancellationToken)
    {
        if (!await access.CanAccessAsync(request.CustomerId, request.AccessToken, cancellationToken))
        {
            return Result.Failure<WalletTopUpResponse>(WalletTopUpErrors.NotFound);
        }

        Result<long> rialAmount = WalletTopUpInputPolicy.TomanToRial(request.AmountMinorUnits);
        if (rialAmount.IsFailure)
        {
            return Result.Failure<WalletTopUpResponse>(rialAmount.Error);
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
            return Result.Failure<WalletTopUpResponse>(ensured.Error);
        }

        return await sender.Send(
            new SubmitWalletTopUpCommand(
                request.ActorId,
                request.CustomerId,
                rialAmount.Value,
                request.ReferenceNumber,
                request.ReceiptObjectKey,
                request.Note,
                request.IdempotencyKey),
            cancellationToken);
    }
}
