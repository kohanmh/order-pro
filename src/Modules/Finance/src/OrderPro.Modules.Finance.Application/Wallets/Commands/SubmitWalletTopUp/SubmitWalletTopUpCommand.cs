using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.SubmitWalletTopUp;

public sealed record SubmitWalletTopUpCommand(
    Guid ActorId,
    Guid CustomerId,
    long AmountMinorUnits,
    string ReferenceNumber,
    string? ReceiptObjectKey,
    string Note,
    string IdempotencyKey) : ICommand<WalletTopUpResponse>;

internal sealed class SubmitWalletTopUpCommandValidator : AbstractValidator<SubmitWalletTopUpCommand>
{
    public SubmitWalletTopUpCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.AmountMinorUnits).GreaterThan(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Note).MaximumLength(2000);
        RuleFor(x => x.ReferenceNumber).MaximumLength(100);
    }
}

internal sealed class SubmitWalletTopUpCommandHandler(
    IWalletRepository wallets,
    IWalletTopUpRepository topUps,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<SubmitWalletTopUpCommand, WalletTopUpResponse>
{
    public Task<Result<WalletTopUpResponse>> Handle(
        SubmitWalletTopUpCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async ct =>
            {
                string key = request.IdempotencyKey.Trim();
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

                topUps.Insert(submitted.Value);
                return WalletMappings.TopUp(submitted.Value, false);
            },
            WalletTopUpErrors.ConcurrencyConflict,
            WalletTopUpErrors.WriteConflict,
            cancellationToken);
}
