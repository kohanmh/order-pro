using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.ArchivePromotion;

internal sealed class ArchivePromotionCommandHandler(
    IPromotionRepository promotionRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchivePromotionCommand>
{
    public async Task<Result> Handle(ArchivePromotionCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("promotions", request.Id);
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

        Promotion? promotion = await promotionRepository.GetAsync(request.Id, cancellationToken);
        if (promotion is null)
        {
            return Result.Failure(PromotionErrors.NotFound(request.Id));
        }

        promotionRepository.SetOriginalRowVersion(promotion, rowVersion.Value);
        promotion.Archive();
        Result receipt = MutationReceiptWriter.Insert(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            promotion.Id,
            "promotion-archive",
            dateTimeProvider.UtcNow);
        if (receipt.IsFailure)
        {
            return receipt;
        }

        return await unitOfWork.SaveAsync(
            PromotionErrors.ConcurrencyConflict,
            PromotionErrors.CodeAlreadyExists,
            cancellationToken);
    }
}
