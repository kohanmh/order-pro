using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Categories.Commands.ArchiveCategory;

internal sealed class ArchiveCategoryCommandHandler(
    ICategoryCommandRepository categoryRepository,
    IBusinessIdempotency<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveCategoryCommand, ArchiveCategoryResponse>
{
    public async Task<Result<ArchiveCategoryResponse>> Handle(
        ArchiveCategoryCommand request,
        CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<CatalogWriteModule, Result<Guid>>> operation = CatalogOperations.ArchiveCategory(request, actor);
        if (operation.IsFailure)
        {
            return Result.Failure<ArchiveCategoryResponse>(operation.Error);
        }

        int archivedCount = 0;

        async Task<Result<Guid>> StageAsync(IIdempotencyReservationScope<CatalogWriteModule> receipt, CancellationToken token)
        {
            Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, CategoryErrors.InvalidRowVersion);
            if (rowVersion.IsFailure)
            {
                return Result.Failure<Guid>(rowVersion.Error);
            }

            Category? category = await categoryRepository.GetByIdAsync(request.Id, token);
            if (category is null)
            {
                return Result.Failure<Guid>(CategoryErrors.NotFound(request.Id));
            }

            if (await categoryRepository.WouldArchiveOrphanActiveProductsAsync(category.Id, token))
            {
                return Result.Failure<Guid>(CategoryErrors.WouldOrphanActiveProduct);
            }

            categoryRepository.SetOriginalRowVersion(category, rowVersion.Value);
            category.Archive();
            int archived = 1;
            IReadOnlySet<Guid> descendants = await categoryRepository.GetDescendantIdsAsync(category.Id, token);
            foreach (Guid descendantId in descendants)
            {
                Category? descendant = await categoryRepository.GetForUpdateAsync(descendantId, token);
                if (descendant is null || !descendant.IsActive)
                {
                    continue;
                }

                descendant.Archive();
                archived++;
            }

            receipt.SetCompletionTime(dateTimeProvider.UtcNow);

            archivedCount = archived;
            return Result.Success(category.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                // Prior receipts preserve the resource ID; replay reports zero new archives.
                archivedCount = 0;
                return await idempotency.ExecuteAsync(operation.Value, StageAsync, token);
            },
            CategoryErrors.ConcurrencyConflict, CategoryErrors.SlugAlreadyExists, cancellationToken);

        return result.IsFailure ? Result.Failure<ArchiveCategoryResponse>(result.Error) : Result.Success(new ArchiveCategoryResponse(archivedCount));
    }
}
