using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Domain;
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
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveCategoryCommand, ArchiveCategoryResponse>
{
    public async Task<Result<ArchiveCategoryResponse>> Handle(
        ArchiveCategoryCommand request,
        CancellationToken cancellationToken)
    {
        string fingerprint = CatalogIdempotency.Fingerprint(nameof(ArchiveCategoryCommandHandler), "categories", request.Id);
        Result<BusinessIdempotencyRequest> operation = CatalogIdempotency.CreateRequest(actor.GetActor(), request.IdempotencyKey, fingerprint);
        if (operation.IsFailure)
        {
            return Result.Failure<ArchiveCategoryResponse>(operation.Error);
        }

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation.Value, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation is { Status: BusinessIdempotencyStatus.Replay, ResourceId: not null }
                    ? Result.Success(new ArchiveCategoryResponse(0))
                    : Result.Failure<ArchiveCategoryResponse>(CatalogErrors.IdempotencyConflict);
            }

            Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, CategoryErrors.InvalidRowVersion);
            if (rowVersion.IsFailure)
            {
                return Result.Failure<ArchiveCategoryResponse>(rowVersion.Error);
            }

            Category? category = await categoryRepository.GetByIdAsync(request.Id, token);
            if (category is null)
            {
                return Result.Failure<ArchiveCategoryResponse>(CategoryErrors.NotFound(request.Id));
            }

            if (await categoryRepository.WouldArchiveOrphanActiveProductsAsync(category.Id, token))
            {
                return Result.Failure<ArchiveCategoryResponse>(CategoryErrors.WouldOrphanActiveProduct);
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

            idempotency.Complete(reservation, category.Id, dateTimeProvider.UtcNow);

            return Result.Success(new ArchiveCategoryResponse(archived));
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            CategoryErrors.ConcurrencyConflict, CategoryErrors.SlugAlreadyExists, cancellationToken);

        return result.IsFailure ? Result.Failure<ArchiveCategoryResponse>(result.Error) : (Result<ArchiveCategoryResponse>)result;
    }
}
