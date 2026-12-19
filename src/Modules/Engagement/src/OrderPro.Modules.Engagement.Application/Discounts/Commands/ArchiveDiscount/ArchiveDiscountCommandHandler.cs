using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.ArchiveDiscount;

internal sealed class ArchiveDiscountCommandHandler(
    IDiscountRepository discountRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveDiscountCommand>
{
    public async Task<Result> Handle(ArchiveDiscountCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("discounts", request.Id);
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
        discount.SetActive(false);
        Result receipt = MutationReceiptWriter.Insert(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            discount.Id,
            "discount-archive",
            dateTimeProvider.UtcNow);
        if (receipt.IsFailure)
        {
            return receipt;
        }

        Result saved = await unitOfWork.SaveAsync(
            DiscountErrors.ConcurrencyConflict,
            DiscountErrors.CodeAlreadyExists,
            cancellationToken);
        if (saved.IsSuccess)
        {
            DiscountSchemeLoader.InvalidateAudienceCache();
        }

        return saved;
    }
}
