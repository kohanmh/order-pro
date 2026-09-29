using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Application.Abstractions.Notifications;
using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Campaigns;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.QueuePushCampaign;

internal sealed class QueuePushCampaignCommandHandler(
    IPushCampaignRepository campaignRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    INotificationClient notificationClient,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<QueuePushCampaignCommand>
{
    public async Task<Result> Handle(QueuePushCampaignCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(request.Id, request.RowVersion);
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

        PushCampaign? campaign = await campaignRepository.GetAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result.Failure(CampaignErrors.NotFound(request.Id));
        }

        DateTime now = dateTimeProvider.UtcNow;
        Result queued = campaign.Queue(now);
        if (queued.IsFailure)
        {
            return queued;
        }

        campaignRepository.SetOriginalRowVersion(campaign, rowVersion.Value);
        Result receipt = MutationReceiptWriter.Insert(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            campaign.Id,
            "queue",
            now);
        if (receipt.IsFailure)
        {
            return receipt;
        }

        Result saved = await unitOfWork.SaveAsync(
            CampaignErrors.ConcurrencyConflict,
            CampaignErrors.OperationConflict,
            cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        bool broadcast = campaign.AudienceKind == CampaignAudienceKind.All;
        Result<int> sent = await notificationClient.EnqueuePushAsync(
            broadcast,
            [],
            campaign.Title,
            campaign.Body,
            campaign.TargetPath,
            campaign.MediaObjectKey,
            campaign.Id.ToString("N"),
            $"campaign:{campaign.Id:N}:push",
            request.AccessToken,
            cancellationToken);
        return sent.IsFailure ? Result.Failure(sent.Error) : Result.Success();
    }
}
