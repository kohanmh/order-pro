using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Banners.Commands.CreateBanner;

internal sealed class CreateBannerCommandHandler(
    IBannerRepository bannerRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateBannerCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateBannerCommand request, CancellationToken cancellationToken)
    {
        Guid[] customerIds = IdentifierNormalizer.Normalize(request.CustomerIds);
        Guid[] customerCategoryIds = IdentifierNormalizer.Normalize(request.CustomerCategoryIds);
        string fingerprint = IdempotencyFingerprint.Compute(
            request.Title,
            request.MediaObjectKey,
            request.TargetPath,
            request.SortOrder,
            request.StartsAtUtc,
            request.EndsAtUtc,
            string.Join(',', customerIds),
            string.Join(',', customerCategoryIds));

        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(receiptRepository, request.IdempotencyKey, fingerprint, cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure<Guid>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return replay.ResourceId;
        }

        Result<BannerImagePlan> imagePlan = await BannerImagePlanner.PlanAsync(storage, request.TargetPath, cancellationToken);

        if (imagePlan.IsFailure)
        {
            return Result.Failure<Guid>(imagePlan.Error);
        }

        Result<Banner> created = Banner.Create(
            request.Title,
            request.MediaObjectKey,
            imagePlan.Value.LogicalPath ?? string.Empty,
            request.SortOrder,
            request.StartsAtUtc,
            request.EndsAtUtc,
            dateTimeProvider.UtcNow,
            customerIds,
            customerCategoryIds);

        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        Banner banner = created.Value;
        Result receipt = MutationReceiptWriter.Insert(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            banner.Id,
            "banner-create",
            dateTimeProvider.UtcNow);
        if (receipt.IsFailure)
        {
            return Result.Failure<Guid>(receipt.Error);
        }

        bannerRepository.Insert(banner);
        Result saveResult = await unitOfWork.SaveAsync(BannerErrors.ConcurrencyConflict, BannerErrors.ConcurrencyConflict, cancellationToken);

        if (saveResult.IsFailure)
        {
            return Result.Failure<Guid>(saveResult.Error);
        }

        if (imagePlan.Value.TempSource is not null)
        {
            await storage.MoveAsync(imagePlan.Value.TempSource, StorageFolderKeys.Banner, cancellationToken);
        }

        return banner.Id;
    }
}
