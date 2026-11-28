using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Categories.Commands.CreateCategory;

internal sealed class CreateCategoryCommandHandler(
    ICategoryRepository categoryRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateCategoryCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateCategoryCommand request, CancellationToken cancellationToken)
    {
        Guid[] paymentMethodIds = IdentifierNormalizer.Normalize(request.PaymentMethodIds);
        Guid[] deliveryMethodIds = IdentifierNormalizer.Normalize(request.DeliveryMethodIds);
        string fingerprint = IdempotencyFingerprint.Compute(
            request.Name,
            request.Slug,
            request.ParentId,
            request.ImagePath,
            request.SortOrder,
            request.TaxRateId,
            request.IsActive,
            string.Join(',', paymentMethodIds),
            string.Join(',', deliveryMethodIds));

        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure<Guid>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return replay.ResourceId;
        }

        if (request.ParentId.HasValue
            && !await categoryRepository.ExistsAsync(request.ParentId.Value, cancellationToken))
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

        if (await categoryRepository.IsSlugTakenAsync(category.Slug, null, cancellationToken))
        {
            return Result.Failure<Guid>(CategoryErrors.SlugAlreadyExists);
        }

        categoryRepository.Insert(category);
        receiptRepository.Insert(CatalogMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            category.Id,
            dateTimeProvider.UtcNow));

        Result saveResult = await unitOfWork.SaveAsync(
            CategoryErrors.ConcurrencyConflict,
            CategoryErrors.SlugAlreadyExists,
            cancellationToken);

        return saveResult.IsFailure ? Result.Failure<Guid>(saveResult.Error) : category.Id;
    }
}
