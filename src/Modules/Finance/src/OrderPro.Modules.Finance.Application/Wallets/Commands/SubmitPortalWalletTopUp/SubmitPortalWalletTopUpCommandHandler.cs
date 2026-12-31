using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using MediatR;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Wallets.Commands.SubmitWalletTopUp;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.SubmitPortalWalletTopUp;

internal sealed class SubmitPortalWalletTopUpCommandHandler(
    ICustomerStoreAccessApi customers,
    IWalletCommandRepository wallets,
    IWalletLedgerCommandRepository ledgers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork,
    ISender sender)
    : ICommandHandler<SubmitPortalWalletTopUpCommand, WalletTopUpResponse>
{
    public async Task<Result<WalletTopUpResponse>> Handle(
        SubmitPortalWalletTopUpCommand request,
        CancellationToken cancellationToken)
    {
        if (!await customers.CanAccessFinancialScopeAsync(
                request.ActorId,
                request.CustomerId,
                cancellationToken))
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
