using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.DeletePushCampaign;

internal sealed class DeletePushCampaignCommandHandler(
    IPushCampaignCommandRepository campaignRepository,
    IBusinessIdempotency<EngagementWriteModule> idempotency,
    IEngagementMutationCommitter mutationCommitter,
    ICampaignReceiptRetirement receiptRetirement,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<DeletePushCampaignCommand>
{
    public async Task<Result> Handle(DeletePushCampaignCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("delete", request.Id, request.RowVersion);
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

        Result canDelete = campaign.EnsureCanDelete();
        if (canDelete.IsFailure)
        {
            return canDelete;
        }

        campaignRepository.SetOriginalRowVersion(campaign, rowVersion.Value);
        campaignRepository.Delete(campaign);

        EngagementMutationCommit committed = await mutationCommitter.CommitAsync(operation, campaign.Id, dateTimeProvider.UtcNow,
            CampaignErrors.ConcurrencyConflict, CampaignErrors.OperationConflict, cancellationToken, ct => receiptRetirement.RetireAsync(campaign.Id, ct));
        return committed.Result.IsSuccess ? Result.Success() : Result.Failure(committed.Result.Error);
    }
}
