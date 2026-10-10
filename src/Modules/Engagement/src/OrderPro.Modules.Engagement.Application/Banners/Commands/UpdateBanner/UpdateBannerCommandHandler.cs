using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Domain.Campaigns;

namespace OrderPro.Modules.Engagement.Application.Banners.Commands.UpdateBanner;

internal sealed class UpdateBannerCommandHandler(
    IBannerRepository bannerRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateBannerCommand>
{
    public async Task<Result> Handle(UpdateBannerCommand request, CancellationToken cancellationToken)
    {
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
            request.AudienceJson);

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

        Result configured = banner.Configure(
            request.Title,
            request.MediaObjectKey,
            request.TargetPath,
            request.SortOrder,
            request.StartsAtUtc,
            request.EndsAtUtc,
            request.IsActive,
            dateTimeProvider.UtcNow,
            request.AudienceJson);
        if (configured.IsFailure)
        {
            return configured;
        }

        bannerRepository.SetOriginalRowVersion(banner, rowVersion.Value);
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

        return await unitOfWork.SaveAsync(
            BannerErrors.ConcurrencyConflict,
            BannerErrors.ConcurrencyConflict,
            cancellationToken);
    }
}
