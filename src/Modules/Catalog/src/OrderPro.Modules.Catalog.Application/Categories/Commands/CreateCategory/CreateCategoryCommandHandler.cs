using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Categories.Commands.CreateCategory;

internal sealed class CreateCategoryCommandHandler(
    ICategoryCommandRepository categoryRepository,
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateCategoryCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateCategoryCommand request, CancellationToken cancellationToken)
    {
        Guid[] paymentMethodIds = IdentifierNormalizer.Normalize(request.PaymentMethodIds);
        Guid[] deliveryMethodIds = IdentifierNormalizer.Normalize(request.DeliveryMethodIds);
        string fingerprint = CatalogIdempotency.Fingerprint(nameof(CreateCategoryCommandHandler),
            request.Name,
            request.Slug,
            request.ParentId,
            request.ImagePath,
            request.SortOrder,
            request.TaxRateId,
            request.IsActive,
            paymentMethodIds,
            deliveryMethodIds);

        Result<BusinessIdempotencyRequest> operation = CatalogIdempotency.CreateRequest(actor.GetActor(), request.IdempotencyKey, fingerprint);
        if (operation.IsFailure)
        {
            return Result.Failure<Guid>(operation.Error);
        }

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation.Value, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation is { Status: BusinessIdempotencyStatus.Replay, ResourceId: Guid resourceId }
                    ? Result.Success(resourceId)
                    : Result.Failure<Guid>(CatalogErrors.IdempotencyConflict);
            }

            if (request.ParentId.HasValue
                && !await categoryRepository.ExistsAsync(request.ParentId.Value, token))
            {
                return Result.Failure<Guid>(CategoryErrors.ParentNotFound);
            }

            Result<Category> createResult = Category.Create(
                request.Name,
                request.Slug,
                request.ParentId,
                dateTimeProvider.UtcNow);

            if (createResult.IsFailure)
            {
                return Result.Failure<Guid>(createResult.Error);
            }

            Category category = createResult.Value;
            Result updateResult = category.Update(
                request.Name,
                request.Slug,
                request.ParentId,
                new HashSet<Guid>(),
                request.ImagePath,
                request.SortOrder,
                request.TaxRateId,
                request.IsActive);

            if (updateResult.IsFailure)
            {
                return Result.Failure<Guid>(updateResult.Error);
            }

            category.ReplaceMethodRestrictions(paymentMethodIds, deliveryMethodIds);

            if (await categoryRepository.IsSlugTakenAsync(category.Slug, null, token))
            {
                return Result.Failure<Guid>(CategoryErrors.SlugAlreadyExists);
            }

            categoryRepository.Add(category);
            idempotency.Complete(reservation, category.Id, dateTimeProvider.UtcNow);

            return Result.Success(category.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            CategoryErrors.ConcurrencyConflict, CategoryErrors.SlugAlreadyExists, cancellationToken);

        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}
