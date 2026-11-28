using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Abstractions.MarketingIntel;
using OrderPro.Modules.Engagement.Application.Abstractions.Notifications;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.QueuePushCampaign;

internal sealed class QueuePushCampaignCommandHandler(
    IPushCampaignRepository campaignRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    INotificationClient notificationClient,
    ICustomersClient customersClient,
    IMarketingIntelAudience marketingIntel,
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
        bool broadcast = campaign.AudienceKind == CampaignAudienceKind.All;
        IReadOnlyList<Guid> userIds = [];
        if (!broadcast)
        {
            Result<IReadOnlyList<Guid>> resolved = await ResolveAudienceAsync(campaign, request.AccessToken, cancellationToken);
            if (resolved.IsFailure)
            {
                return Result.Failure(resolved.Error);
            }

            userIds = resolved.Value;
            (Guid UserId, string SubscriptionReference)[] targets =
                [.. userIds.Select(id => (id, $"user:{id:N}"))];
            Result snapshot = campaign.SnapshotRecipients(targets, now);
            if (snapshot.IsFailure)
            {
                return snapshot;
            }
        }

        Result queued = campaign.Queue(now);
        if (queued.IsFailure)
        {
            return queued;
        }

        int recipientCount = broadcast ? 0 : userIds.Count;
        int subscriptionCount = broadcast ? 1 : userIds.Count;
        Result started = campaign.Start(recipientCount, subscriptionCount, now);
        if (started.IsFailure)
        {
            return started;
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

        if (campaign.Status == CampaignStatus.NoRecipients)
        {
            return Result.Success();
        }

        Result<int> sent = await notificationClient.EnqueuePushAsync(
            broadcast,
            userIds,
            campaign.Title,
            campaign.Body,
            campaign.TargetPath,
            campaign.MediaObjectKey,
            campaign.Id.ToString("N"),
            $"campaign:{campaign.Id:N}:push",
            request.AccessToken,
            cancellationToken);

        if (sent.IsFailure)
        {
            campaign.RecordError(sent.Error.Description, dateTimeProvider.UtcNow);
            await unitOfWork.SaveAsync(
                CampaignErrors.ConcurrencyConflict,
                CampaignErrors.OperationConflict,
                cancellationToken);
            return Result.Failure(sent.Error);
        }

        int delivered = Math.Clamp(sent.Value, 0, campaign.SubscriptionCount);
        int failed = campaign.SubscriptionCount - delivered;
        Result completed = campaign.Complete(delivered, failed, dateTimeProvider.UtcNow);
        if (completed.IsFailure)
        {
            campaign.RecordError(completed.Error.Description, dateTimeProvider.UtcNow);
            await unitOfWork.SaveAsync(
                CampaignErrors.ConcurrencyConflict,
                CampaignErrors.OperationConflict,
                cancellationToken);
            return completed;
        }

        return await unitOfWork.SaveAsync(
            CampaignErrors.ConcurrencyConflict,
            CampaignErrors.OperationConflict,
            cancellationToken);
    }

    private async Task<Result<IReadOnlyList<Guid>>> ResolveAudienceAsync(
        PushCampaign campaign,
        string accessToken,
        CancellationToken cancellationToken)
    {
        Guid[] categories = [];
        Guid[] stores = [];
        Guid? segmentId = null;
        try
        {
            using var document = JsonDocument.Parse(
                string.IsNullOrWhiteSpace(campaign.AudienceSpecification) ? "{}" : campaign.AudienceSpecification);
            JsonElement root = document.RootElement;
            categories = ReadIds(root, "CustomerCategoryIds");
            stores = ReadIds(root, "StoreCategoryIds");
            if (root.TryGetProperty("SegmentId", out JsonElement segmentElement)
                && segmentElement.ValueKind == JsonValueKind.String
                && segmentElement.TryGetGuid(out Guid parsed)
                && parsed != Guid.Empty)
            {
                segmentId = parsed;
            }
        }
        catch (JsonException)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        if (campaign.AudienceKind == CampaignAudienceKind.Segment && segmentId is Guid segment)
        {
            return await marketingIntel.GetSegmentUserIdsAsync(segment, accessToken, cancellationToken);
        }

        return await customersClient.ResolveUserIdsAsync(categories, stores, accessToken, cancellationToken);
    }

    private static Guid[] ReadIds(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var ids = new List<Guid>();
        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.TryGetGuid(out Guid id) && id != Guid.Empty)
            {
                ids.Add(id);
            }
        }

        return [.. ids];
    }
}
