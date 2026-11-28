using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.UpdatePromotion;

internal sealed class UpdatePromotionCommandHandler(
    IPromotionRepository promotionRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdatePromotionCommand>
{
    public async Task<Result> Handle(UpdatePromotionCommand request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.ValueKind, true, out PromotionValueKind kind))
        {
            return Result.Failure(PromotionErrors.InvalidConfiguration);
        }

        string fingerprint = IdempotencyFingerprint.Compute(
            request.Id,
            request.Code,
            kind,
            request.Value,
            request.MinimumAmount,
            request.UsageLimit,
            request.Budget,
            request.StartsAtUtc,
            request.EndsAtUtc,
            request.IsActive,
            request.RowVersion);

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

        Result configured = promotion.Configure(
            request.Code,
            kind,
            request.Value,
            request.MinimumAmount,
            request.UsageLimit,
            request.Budget,
            request.StartsAtUtc,
            request.EndsAtUtc,
            request.IsActive);
        if (configured.IsFailure)
        {
            return configured;
        }

        if (await promotionRepository.IsCodeTakenAsync(promotion.Code, promotion.Id, cancellationToken))
        {
            return Result.Failure(PromotionErrors.CodeAlreadyExists);
        }

        promotionRepository.SetOriginalRowVersion(promotion, rowVersion.Value);
        Result receipt = MutationReceiptWriter.Insert(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            promotion.Id,
            "promotion-update",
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
