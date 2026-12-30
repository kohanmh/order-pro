using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Categories.Commands.UpdateCategory;

internal sealed class UpdateCategoryCommandHandler(
    ICategoryCommandRepository categoryRepository,
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateCategoryCommand>
{
    public async Task<Result> Handle(UpdateCategoryCommand request, CancellationToken cancellationToken)
    {
        Guid[] paymentMethodIds = IdentifierNormalizer.Normalize(request.PaymentMethodIds);
        Guid[] deliveryMethodIds = IdentifierNormalizer.Normalize(request.DeliveryMethodIds);
        string fingerprint = CatalogIdempotency.Fingerprint(nameof(UpdateCategoryCommandHandler),
            request.Id,
            request.Name,
            request.Slug,
            request.ParentId,
            request.ImagePath,
            request.SortOrder,
            request.TaxRateId,
            request.IsActive,
            paymentMethodIds,
            deliveryMethodIds,
            request.RowVersion);

        Result<BusinessIdempotencyRequest> operation = CatalogIdempotency.CreateRequest(actor.GetActor(), request.IdempotencyKey, fingerprint);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation.Value, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation is { Status: BusinessIdempotencyStatus.Replay, ResourceId: not null }
                    ? Result.Success()
                    : Result.Failure(CatalogErrors.IdempotencyConflict);
            }

            Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, CategoryErrors.InvalidRowVersion);
            if (rowVersion.IsFailure)
            {
                return Result.Failure(rowVersion.Error);
            }

            Category? category = await categoryRepository.GetForUpdateAsync(request.Id, token);
            if (category is null)
            {
                return Result.Failure(CategoryErrors.NotFound(request.Id));
            }

            if (request.ParentId.HasValue
                && !await categoryRepository.ExistsAsync(request.ParentId.Value, token))
            {
                return Result.Failure(CategoryErrors.ParentNotFound);
            }

            IReadOnlySet<Guid> descendants = await categoryRepository.GetDescendantIdsAsync(
                category.Id,
                token);

            Result updateResult = category.Update(
                request.Name,
                request.Slug,
                request.ParentId,
                descendants,
                request.ImagePath,
                request.SortOrder,
                request.TaxRateId,
                request.IsActive);

            if (updateResult.IsFailure)
            {
                return updateResult;
            }

            await categoryRepository.ReplaceMethodRestrictionsAsync(
                category.Id,
                paymentMethodIds,
                deliveryMethodIds,
                token);

            if (await categoryRepository.IsSlugTakenAsync(category.Slug, category.Id, token))
            {
                return Result.Failure(CategoryErrors.SlugAlreadyExists);
            }

            idempotency.Complete(reservation, category.Id, dateTimeProvider.UtcNow);

            categoryRepository.SetOriginalRowVersion(
                category,
                RowVersionParser.AlignWithLoaded(category.RowVersion, rowVersion.Value));

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            CategoryErrors.ConcurrencyConflict, CategoryErrors.SlugAlreadyExists, cancellationToken);

        return result;
    }
}
