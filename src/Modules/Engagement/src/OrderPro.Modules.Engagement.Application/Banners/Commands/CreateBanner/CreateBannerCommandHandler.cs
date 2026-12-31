using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Banners.Commands.CreateBanner;

internal sealed class CreateBannerCommandHandler(
    IBannerCommandRepository bannerRepository,
    IBusinessIdempotency<EngagementWriteModule> idempotency,
    IEngagementMutationCommitter mutationCommitter,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<CreateBannerCommand, Guid>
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

        IdempotencyExecution<EngagementWriteModule, Result<Guid>> operation =
            EngagementIdempotencyOperations.Mutation(request.IdempotencyKey, fingerprint);
        IdempotencyInspection<Result<Guid>> replay = await idempotency.InspectAsync(operation, cancellationToken);
        if (replay.HasResult)
        {
            return replay.Result;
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
        bannerRepository.Add(banner);
        EngagementMutationCommit committed = await mutationCommitter.CommitAsync(operation, banner.Id, dateTimeProvider.UtcNow,
            BannerErrors.ConcurrencyConflict, BannerErrors.ConcurrencyConflict, cancellationToken);
        if (!committed.Applied)
        {
            return committed.Result;
        }

        if (imagePlan.Value.TempSource is not null)
        {
            await storage.MoveAsync(imagePlan.Value.TempSource, StorageFolderKeys.Banner, cancellationToken);
        }

        return banner.Id;
    }
}
