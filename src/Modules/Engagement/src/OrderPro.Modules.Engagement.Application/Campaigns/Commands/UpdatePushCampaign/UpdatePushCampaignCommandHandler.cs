using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Application.Campaigns.Commands.CreatePushCampaign;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.UpdatePushCampaign;

internal sealed class UpdatePushCampaignCommandHandler(
    IPushCampaignCommandRepository campaignRepository,
    IBusinessIdempotency<EngagementWriteModule> idempotency,
    IEngagementMutationCommitter mutationCommitter,
    ICustomersClient customersClient,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<UpdatePushCampaignCommand>
{
    public async Task<Result> Handle(UpdatePushCampaignCommand request, CancellationToken cancellationToken)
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
            return Result.Failure(audience.Error);
        }

        (CampaignAudienceKind kind, Guid[] categories, Guid[] stores, string audienceJson) = audience.Value;
        Result categoriesValid = await customersClient.ValidateCampaignCategoriesAsync(
            categories,
            stores,
            request.AccessToken,
            cancellationToken);
        if (categoriesValid.IsFailure)
        {
            return Result.Failure(categoriesValid.Error);
        }

        string fingerprint = IdempotencyFingerprint.Compute(
            request.Id,
            request.Title,
            request.Body,
            kind,
            string.Join(',', categories),
            string.Join(',', stores),
            request.SegmentId,
            request.TargetPath,
            request.MediaObjectKey,
            request.RowVersion);

        IdempotencyExecution<EngagementWriteModule, Result<Guid>> operation =
            EngagementIdempotencyOperations.Mutation(request.IdempotencyKey, fingerprint);
        IdempotencyInspection<Result<Guid>> replay = await idempotency.InspectAsync(operation, cancellationToken);
        if (replay.HasResult)
        {
            return replay.Result.IsSuccess ? Result.Success() : Result.Failure(replay.Result.Error);
        }

        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, EngagementErrors.InvalidRowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure(rowVersion.Error);
        }

        PushCampaign? campaign = await campaignRepository.GetByIdAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result.Failure(CampaignErrors.NotFound(request.Id));
        }

        DateTime now = dateTimeProvider.UtcNow;
        Result edited = campaign.Edit(
            request.Title,
            request.Body,
            kind,
            request.TargetPath,
            request.MediaObjectKey,
            now);
        if (edited.IsFailure)
        {
            return edited;
        }

        Result specification = campaign.SetAudienceSpecification(audienceJson, now);
        if (specification.IsFailure)
        {
            return specification;
        }

        campaignRepository.SetOriginalRowVersion(campaign, rowVersion.Value);
        EngagementMutationCommit committed = await mutationCommitter.CommitAsync(operation, campaign.Id, now,
            CampaignErrors.ConcurrencyConflict, CampaignErrors.OperationConflict, cancellationToken);
        return committed.Result.IsSuccess ? Result.Success() : Result.Failure(committed.Result.Error);
    }
}
