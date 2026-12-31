using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.SubmitWalletTopUp;

internal sealed class SubmitWalletTopUpCommandHandler(
    IWalletCommandRepository wallets,
    IWalletTopUpCommandRepository topUps,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<SubmitWalletTopUpCommand, WalletTopUpResponse>
{
    public Task<Result<WalletTopUpResponse>> Handle(
        SubmitWalletTopUpCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async ct =>
            {
                string key = IdempotencyKey.Create(request.IdempotencyKey).Value;
                string fingerprint = FinanceFingerprint.Compute(new
                {
                    actor = request.ActorId,
                    customerId = request.CustomerId,
                    amountMinorUnits = request.AmountMinorUnits,
                    reference = request.ReferenceNumber.Trim(),
                    receipt = (request.ReceiptObjectKey ?? string.Empty).Trim(),
                    note = request.Note.Trim()
                });

                WalletTopUpRequest? existing = await topUps.GetByIdempotencyKeyAsync(key, ct);
                if (existing is not null)
                {
                    return existing.RequestFingerprint.Equals(fingerprint, StringComparison.Ordinal)
                        ? WalletMappings.TopUp(existing, true)
                        : Result.Failure<WalletTopUpResponse>(WalletTopUpErrors.IdempotencyConflict);
                }

                Wallet? wallet = await wallets.LockByCustomerIdAsync(request.CustomerId, ct);
                if (wallet is null)
                {
                    return Result.Failure<WalletTopUpResponse>(WalletErrors.WalletNotFound);
                }

                if (!wallet.IsActive)
                {
                    return Result.Failure<WalletTopUpResponse>(WalletErrors.Inactive);
                }

                Result<WalletTopUpRequest> submitted = WalletTopUpRequest.Submit(
                    wallet.Id,
                    request.CustomerId,
                    request.ActorId,
                    request.AmountMinorUnits,
                    request.ReferenceNumber,
                    request.ReceiptObjectKey,
                    request.Note,
                    key,
                    fingerprint,
                    clock.UtcNow);
                if (submitted.IsFailure)
                {
                    return Result.Failure<WalletTopUpResponse>(submitted.Error);
                }

                topUps.Add(submitted.Value);
                return WalletMappings.TopUp(submitted.Value, false);
            },
            WalletTopUpErrors.ConcurrencyConflict,
            WalletTopUpErrors.WriteConflict,
            cancellationToken);
}
