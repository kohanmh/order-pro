using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.BuildingBlocks.Application.Idempotency;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.CreatePushCampaign;

internal sealed class CreatePushCampaignCommandHandler(
    IPushCampaignCommandRepository campaignRepository,
    IBusinessIdempotency<EngagementWriteModule> idempotency,
    IEngagementMutationCommitter mutationCommitter,
    ICustomersClient customersClient,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<CreatePushCampaignCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreatePushCampaignCommand request, CancellationToken cancellationToken)
    {
        Result<(CampaignAudienceKind Kind, Guid[] Categories, Guid[] Stores, string Json)> audience =
            CampaignAudienceComposer.Compose(
                request.AudienceKind,
                request.CustomerCategoryIds,
                request.StoreCategoryIds,
                request.SegmentId,
                request.ConfirmBroadcast);
        if (audience.IsFailure)
        {
            return Result.Failure<Guid>(audience.Error);
        }

        (CampaignAudienceKind kind, Guid[] categories, Guid[] stores, string audienceJson) = audience.Value;
        Result categoriesValid = await customersClient.ValidateCampaignCategoriesAsync(
            categories,
            stores,
            request.AccessToken,
            cancellationToken);
        if (categoriesValid.IsFailure)
        {
            return Result.Failure<Guid>(categoriesValid.Error);
        }

        string fingerprint = IdempotencyFingerprint.Compute(
            request.Title,
            request.Body,
            kind,
            string.Join(',', categories),
            string.Join(',', stores),
            request.SegmentId,
            request.TargetPath,
            request.MediaObjectKey);

        IdempotencyExecution<EngagementWriteModule, Result<Guid>> operation =
            EngagementIdempotencyOperations.Mutation(request.IdempotencyKey, fingerprint);
        IdempotencyInspection<Result<Guid>> replay = await idempotency.InspectAsync(operation, cancellationToken);
        if (replay.HasResult)
        {
            return replay.Result;
        }

        DateTime now = dateTimeProvider.UtcNow;
        Result<PushCampaign> created = PushCampaign.Create(
            request.ActorId,
            request.Title,
            request.Body,
            kind,
            request.TargetPath,
            request.MediaObjectKey,
            now);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        PushCampaign campaign = created.Value;
        Result specification = campaign.SetAudienceSpecification(audienceJson, now);
        if (specification.IsFailure)
        {
            return Result.Failure<Guid>(specification.Error);
        }

        campaignRepository.Add(campaign);
        EngagementMutationCommit committed = await mutationCommitter.CommitAsync(operation, campaign.Id, now,
            CampaignErrors.ConcurrencyConflict, CampaignErrors.OperationConflict, cancellationToken);
        return committed.Result;
    }
}

internal static class CampaignAudienceComposer
{
    public static Result<(CampaignAudienceKind Kind, Guid[] Categories, Guid[] Stores, string Json)> Compose(
        string value,
        IReadOnlyCollection<Guid>? categoryIds,
        IReadOnlyCollection<Guid>? storeIds,
        Guid? segmentId,
        bool confirmBroadcast)
    {
        Guid[] categories = IdentifierNormalizer.Normalize(categoryIds?.ToArray());
        Guid[] stores = IdentifierNormalizer.Normalize(storeIds?.ToArray());
        if (!Enum.TryParse(value, true, out CampaignAudienceKind kind))
        {
            return Result.Failure<(CampaignAudienceKind, Guid[], Guid[], string)>(CampaignErrors.InvalidAudience);
        }

        Result policy = CampaignAudienceSelectionPolicy.Validate(kind, categories.Length, stores.Length, confirmBroadcast);
        if (policy.IsFailure)
        {
            return Result.Failure<(CampaignAudienceKind, Guid[], Guid[], string)>(policy.Error);
        }

        if (kind == CampaignAudienceKind.Segment && (!segmentId.HasValue || segmentId.Value == Guid.Empty))
        {
            return Result.Failure<(CampaignAudienceKind, Guid[], Guid[], string)>(CampaignErrors.SegmentRequired);
        }

        string json = JsonSerializer.Serialize(new
        {
            CustomerCategoryIds = categories,
            StoreCategoryIds = stores,
            SegmentId = segmentId
        });
        return (kind, categories, stores, json);
    }
}
