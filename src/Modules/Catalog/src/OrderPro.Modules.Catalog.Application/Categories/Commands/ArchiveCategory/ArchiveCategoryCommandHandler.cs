using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Categories.Commands.ArchiveCategory;

internal sealed class ArchiveCategoryCommandHandler(
    ICategoryRepository categoryRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveCategoryCommand, ArchiveCategoryResponse>
{
    public async Task<Result<ArchiveCategoryResponse>> Handle(
        ArchiveCategoryCommand request,
        CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("categories", request.Id);
        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure<ArchiveCategoryResponse>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return new ArchiveCategoryResponse(0);
        }

        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, CategoryErrors.InvalidRowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure<ArchiveCategoryResponse>(rowVersion.Error);
        }

        Category? category = await categoryRepository.GetAsync(request.Id, cancellationToken);
        if (category is null)
        {
            return Result.Failure<ArchiveCategoryResponse>(CategoryErrors.NotFound(request.Id));
        }

        if (await categoryRepository.WouldArchiveOrphanActiveProductsAsync(category.Id, cancellationToken))
        {
            return Result.Failure<ArchiveCategoryResponse>(CategoryErrors.WouldOrphanActiveProduct);
        }

        categoryRepository.SetOriginalRowVersion(category, rowVersion.Value);
        category.Archive();
        int archived = 1;
        IReadOnlySet<Guid> descendants = await categoryRepository.GetDescendantIdsAsync(category.Id, cancellationToken);
        foreach (Guid descendantId in descendants)
        {
            Category? descendant = await categoryRepository.GetForUpdateAsync(descendantId, cancellationToken);
            if (descendant is null || !descendant.IsActive)
            {
                continue;
            }

            descendant.Archive();
            archived++;
        }

        receiptRepository.Insert(CatalogMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            category.Id,
            dateTimeProvider.UtcNow));

        Result saved = await unitOfWork.SaveAsync(
            CategoryErrors.ConcurrencyConflict,
            CategoryErrors.SlugAlreadyExists,
            cancellationToken);
        return saved.IsFailure
            ? Result.Failure<ArchiveCategoryResponse>(saved.Error)
            : new ArchiveCategoryResponse(archived);
    }
}
