using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Banners.Commands.UpdateBanner;

internal sealed class UpdateBannerCommandHandler(
    IBannerRepository bannerRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateBannerCommand>
{
    public async Task<Result> Handle(UpdateBannerCommand request, CancellationToken cancellationToken)
    {
        Guid[] customerIds = IdentifierNormalizer.Normalize(request.CustomerIds);
        Guid[] customerCategoryIds = IdentifierNormalizer.Normalize(request.CustomerCategoryIds);
        string fingerprint = IdempotencyFingerprint.Compute(
            request.Id,
            request.Title,
            request.MediaObjectKey,
            request.TargetPath,
            request.SortOrder,
            request.StartsAtUtc,
            request.EndsAtUtc,
            request.IsActive,
            request.RowVersion,
            string.Join(',', customerIds),
            string.Join(',', customerCategoryIds));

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

        Banner? banner = await bannerRepository.GetAsync(request.Id, cancellationToken);
        if (banner is null)
        {
            return Result.Failure(BannerErrors.NotFound(request.Id));
        }

        if (!RowVersionParser.MatchesLoaded(banner.RowVersion, rowVersion.Value))
        {
            return Result.Failure(BannerErrors.ConcurrencyConflict);
        }

        string previousPath = BannerImagePlanner.Normalize(storage, banner.MediaObjectKey);
        string? logicalPath = previousPath.Length == 0 ? null : previousPath;
        string? tempSource = null;
        if (!BannerImagePlanner.SamePath(storage, request.MediaObjectKey, banner.MediaObjectKey))
        {
            Result<BannerImagePlan> imagePlan = await BannerImagePlanner.PlanAsync(
                storage,
                request.MediaObjectKey,
                cancellationToken);
            if (imagePlan.IsFailure)
            {
                return Result.Failure(imagePlan.Error);
            }

            logicalPath = imagePlan.Value.LogicalPath;
            tempSource = imagePlan.Value.TempSource;
        }

        bannerRepository.SetOriginalRowVersion(banner, banner.RowVersion);

        Result configured = banner.Configure(
            request.Title,
            logicalPath ?? string.Empty,
            request.TargetPath,
            request.SortOrder,
            request.StartsAtUtc,
            request.EndsAtUtc,
            request.IsActive,
            dateTimeProvider.UtcNow);
        if (configured.IsFailure)
        {
            return configured;
        }

        Result audience = bannerRepository.ReplaceAudience(banner, customerIds, customerCategoryIds);
        if (audience.IsFailure)
        {
            return audience;
        }

        Result receipt = MutationReceiptWriter.Insert(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            banner.Id,
            "banner-update",
            dateTimeProvider.UtcNow);
        if (receipt.IsFailure)
        {
            return receipt;
        }

        Result saveResult = await unitOfWork.SaveAsync(
            BannerErrors.ConcurrencyConflict,
            BannerErrors.AudienceConflict,
            cancellationToken);

        if (saveResult.IsFailure)
        {
            return saveResult;
        }

        if (tempSource is not null)
        {
            await storage.MoveAsync(tempSource, StorageFolderKeys.Banner, cancellationToken);
        }

        string storedPath = BannerImagePlanner.Normalize(storage, banner.MediaObjectKey);
        if (previousPath.Length > 0 && !BannerImagePlanner.SamePath(storage, previousPath, storedPath))
        {
            await storage.DeleteAsync(previousPath, cancellationToken);
        }

        return Result.Success();
    }
}
