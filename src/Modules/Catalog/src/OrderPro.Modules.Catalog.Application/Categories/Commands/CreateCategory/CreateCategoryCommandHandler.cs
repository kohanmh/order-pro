using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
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
    IBusinessIdempotency<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateCategoryCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateCategoryCommand request, CancellationToken cancellationToken)
    {
        Guid[] paymentMethodIds = IdentifierNormalizer.Normalize(request.PaymentMethodIds);
        Guid[] deliveryMethodIds = IdentifierNormalizer.Normalize(request.DeliveryMethodIds);
        Result<IdempotencyExecution<CatalogWriteModule, Result<Guid>>> operation = CatalogOperations.CreateCategory(request, actor, paymentMethodIds, deliveryMethodIds);
        if (operation.IsFailure)
        {
            return Result.Failure<Guid>(operation.Error);
        }

        async Task<Result<Guid>> StageAsync(IIdempotencyReservationScope<CatalogWriteModule> receipt, CancellationToken token)
        {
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
            receipt.SetCompletionTime(dateTimeProvider.UtcNow);

            return Result.Success(category.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            async token => await idempotency.ExecuteAsync(operation.Value, StageAsync, token),
            CategoryErrors.ConcurrencyConflict, CategoryErrors.SlugAlreadyExists, cancellationToken);

        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}
