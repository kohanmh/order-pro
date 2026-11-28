using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Banners.Commands.ArchiveBanner;

internal sealed class ArchiveBannerCommandHandler(
    IBannerRepository bannerRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveBannerCommand>
{
    public async Task<Result> Handle(ArchiveBannerCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("banners", request.Id);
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

        bannerRepository.SetOriginalRowVersion(banner, rowVersion.Value);
        banner.Archive();
        Result receipt = MutationReceiptWriter.Insert(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            banner.Id,
            "banner-archive",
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
