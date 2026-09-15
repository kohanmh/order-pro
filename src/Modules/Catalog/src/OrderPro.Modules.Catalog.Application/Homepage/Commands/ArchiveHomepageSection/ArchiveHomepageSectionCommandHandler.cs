using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Domain.Homepage;
using OrderPro.Modules.Catalog.Domain.Receipts;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.ArchiveHomepageSection;

internal sealed class ArchiveHomepageSectionCommandHandler(
    IHomepageSectionRepository homepageSectionRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveHomepageSectionCommand>
{
    public async Task<Result> Handle(ArchiveHomepageSectionCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("homepage-sections", request.Id);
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

        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, HomepageSectionErrors.InvalidRowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure(rowVersion.Error);
        }

        HomepageSection? section = await homepageSectionRepository.GetAsync(request.Id, cancellationToken);
        if (section is null)
        {
            return Result.Failure(HomepageSectionErrors.NotFound(request.Id));
        }

        homepageSectionRepository.SetOriginalRowVersion(section, rowVersion.Value);
        section.Archive(dateTimeProvider.UtcNow);
        receiptRepository.Insert(CatalogMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            section.Id,
            dateTimeProvider.UtcNow));

        return await unitOfWork.SaveAsync(
            HomepageSectionErrors.ConcurrencyConflict,
            HomepageSectionErrors.ConcurrencyConflict,
            cancellationToken);
    }
}
