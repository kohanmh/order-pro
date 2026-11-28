using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Application.Campaigns.Commands.CreatePushCampaign;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.UpdatePushCampaign;

internal sealed class UpdatePushCampaignCommandHandler(
    IPushCampaignRepository campaignRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    ICustomersClient customersClient,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdatePushCampaignCommand>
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
        Result receipt = MutationReceiptWriter.Insert(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            campaign.Id,
            "update",
            now);
        if (receipt.IsFailure)
        {
            return receipt;
        }

        return await unitOfWork.SaveAsync(
            CampaignErrors.ConcurrencyConflict,
            CampaignErrors.OperationConflict,
            cancellationToken);
    }
}
