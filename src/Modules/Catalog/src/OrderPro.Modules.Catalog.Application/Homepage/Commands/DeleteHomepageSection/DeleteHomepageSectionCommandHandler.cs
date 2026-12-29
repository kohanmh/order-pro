using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.DeleteHomepageSection;

internal sealed class DeleteHomepageSectionCommandHandler(
    IHomepageSectionRepository homepageSectionRepository,
    ICatalogMutationIdempotency idempotency,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteHomepageSectionCommand>
{
    public async Task<Result> Handle(DeleteHomepageSectionCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("homepage-sections-delete", request.Id);
        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            idempotency,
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

        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, HomepageSectionErrors.InvalidRowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure(rowVersion.Error);
        }

        HomepageSection? section = await homepageSectionRepository.GetForUpdateAsync(request.Id, cancellationToken);
        if (section is null)
        {
            return Result.Failure(HomepageSectionErrors.NotFound(request.Id));
        }

        return await unitOfWork.SaveInTransactionAsync(
            () =>
            {
                homepageSectionRepository.SetOriginalRowVersion(section, rowVersion.Value);
                homepageSectionRepository.Delete(section);
                idempotency.StageCompleted(
                    request.IdempotencyKey.Trim(),
                    fingerprint,
                    section.Id,
                    dateTimeProvider.UtcNow);
            },
            HomepageSectionErrors.ConcurrencyConflict,
            HomepageSectionErrors.ConcurrencyConflict,
            cancellationToken);
    }
}
