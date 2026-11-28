using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.ReviewWalletTopUp;

public sealed record ReviewWalletTopUpCommand(
    Guid ActorId,
    Guid TopUpId,
    bool Approve,
    string ReviewNote,
    string RowVersion,
    string IdempotencyKey) : ICommand<WalletTopUpResponse>;

internal sealed class ReviewWalletTopUpCommandValidator : AbstractValidator<ReviewWalletTopUpCommand>
{
    public ReviewWalletTopUpCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.TopUpId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.ReviewNote).MaximumLength(2000);
    }
}

internal sealed class ReviewWalletTopUpCommandHandler(
    IWalletRepository wallets,
    IWalletTopUpRepository topUps,
    IWalletTransactionRepository transactions,
    IWalletLedgerRepository ledgers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ReviewWalletTopUpCommand, WalletTopUpResponse>
{
    public Task<Result<WalletTopUpResponse>> Handle(
        ReviewWalletTopUpCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async ct =>
            {
                string reviewKey = request.IdempotencyKey.Trim();
                string fingerprint = FinanceFingerprint.Compute(new
                {
                    id = request.TopUpId,
                    request.Approve,
                    request.ReviewNote
                });

                WalletTopUpRequest? entity = await topUps.GetAsync(request.TopUpId, ct);
                if (entity is null)
                {
                    return Result.Failure<WalletTopUpResponse>(WalletTopUpErrors.NotFound);
                }

                if (entity.Status != WalletTopUpStatus.Pending)
                {
                    return entity.ReviewIdempotencyKey == reviewKey
                        && entity.ReviewFingerprint == fingerprint
                        ? WalletMappings.TopUp(entity, true)
                        : Result.Failure<WalletTopUpResponse>(WalletTopUpErrors.IdempotencyConflict);
                }

                Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion);
                if (rowVersion.IsFailure)
                {
                    return Result.Failure<WalletTopUpResponse>(rowVersion.Error);
                }

                topUps.SetOriginalRowVersion(entity, rowVersion.Value);
                DateTime now = clock.UtcNow;
                Result reviewed = entity.Review(
                    request.Approve,
                    request.ActorId,
                    request.ReviewNote,
                    reviewKey,
                    fingerprint,
                    now);
                if (reviewed.IsFailure)
                {
                    return Result.Failure<WalletTopUpResponse>(reviewed.Error);
                }

                if (request.Approve)
                {
                    Wallet? wallet = await wallets.GetAsync(entity.WalletId, ct);
                    if (wallet is null)
                    {
                        return Result.Failure<WalletTopUpResponse>(WalletErrors.WalletNotFound);
                    }

                    Result deposit = wallet.Deposit(entity.AmountMinorUnits);
                    if (deposit.IsFailure)
                    {
                        return Result.Failure<WalletTopUpResponse>(deposit.Error);
                    }

                    Result<WalletTransaction> transaction = WalletTransaction.Record(
                        wallet.Id,
                        wallet.CustomerId,
                        WalletOperationType.Deposited,
                        entity.AmountMinorUnits,
                        wallet.BalanceMinorUnits,
                        null,
                        entity.Id,
                        "Approved wallet top-up",
                        request.ActorId,
                        now);
                    if (transaction.IsFailure)
                    {
                        return Result.Failure<WalletTopUpResponse>(transaction.Error);
                    }

                    string ledgerKey = $"topup:{entity.Id:N}";
                    Result<WalletLedger> ledger = WalletLedger.Record(
                        wallet.CustomerId,
                        Guid.Empty,
                        WalletOperationType.Deposited,
                        entity.AmountMinorUnits,
                        ledgerKey,
                        now);
                    if (ledger.IsFailure)
                    {
                        return Result.Failure<WalletTopUpResponse>(ledger.Error);
                    }

                    transactions.Insert(transaction.Value);
                    ledgers.Insert(ledger.Value);
                }

                return WalletMappings.TopUp(entity, false);
            },
            WalletTopUpErrors.ConcurrencyConflict,
            WalletTopUpErrors.WriteConflict,
            cancellationToken);
}
