using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Campaigns;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.ActivationDiscount;

internal sealed class ActivationDiscountCommandHandler(
    IDiscountRepository discountRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ActivationDiscountCommand>
{
    public async Task<Result> Handle(ActivationDiscountCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            "discounts-activation",
            request.Id,
            request.IsActive);
        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);
        if (replay.Error is not null)
        {
            return Result.Failure(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return Result.Success();
        }

        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, EngagementErrors.InvalidRowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure(rowVersion.Error);
        }

        Discount? discount = await discountRepository.GetAsync(request.Id, cancellationToken);
        if (discount is null)
        {
            return Result.Failure(DiscountErrors.NotFound(request.Id));
        }

        discountRepository.SetOriginalRowVersion(discount, rowVersion.Value);
        discount.SetActive(request.IsActive);
        Result receipt = MutationReceiptWriter.Insert(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            discount.Id,
            "discount-activation",
            dateTimeProvider.UtcNow);
        if (receipt.IsFailure)
        {
            return receipt;
        }

        return await unitOfWork.SaveAsync(
            DiscountErrors.ConcurrencyConflict,
            DiscountErrors.CodeAlreadyExists,
            cancellationToken);
    }
}
