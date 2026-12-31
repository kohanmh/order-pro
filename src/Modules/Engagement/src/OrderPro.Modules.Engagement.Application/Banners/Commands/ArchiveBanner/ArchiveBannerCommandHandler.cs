using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Banners.Commands.ArchiveBanner;

internal sealed class ArchiveBannerCommandHandler(
    IBannerCommandRepository bannerRepository,
    IBusinessIdempotency<EngagementWriteModule> idempotency,
    IEngagementMutationCommitter mutationCommitter,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<ArchiveBannerCommand>
{
    public async Task<Result> Handle(ArchiveBannerCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("banners", request.Id);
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

        Banner? banner = await bannerRepository.GetByIdAsync(request.Id, cancellationToken);
        if (banner is null)
        {
            return Result.Failure(BannerErrors.NotFound(request.Id));
        }

        bannerRepository.SetOriginalRowVersion(banner, rowVersion.Value);
        banner.Archive();
        EngagementMutationCommit committed = await mutationCommitter.CommitAsync(operation, banner.Id, dateTimeProvider.UtcNow,
            BannerErrors.ConcurrencyConflict, BannerErrors.ConcurrencyConflict, cancellationToken);
        return committed.Result.IsSuccess ? Result.Success() : Result.Failure(committed.Result.Error);
    }
}
