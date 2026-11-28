using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.DeleteHomepageSection;

internal sealed class DeleteHomepageSectionCommandHandler(
    IHomepageSectionRepository homepageSectionRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteHomepageSectionCommand>
{
    public async Task<Result> Handle(DeleteHomepageSectionCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("homepage-sections-delete", request.Id);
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

        HomepageSection? section = await homepageSectionRepository.GetForUpdateAsync(request.Id, cancellationToken);
        if (section is null)
        {
            return Result.Failure(HomepageSectionErrors.NotFound(request.Id));
        }

        homepageSectionRepository.SetOriginalRowVersion(section, rowVersion.Value);
        homepageSectionRepository.Delete(section);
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
