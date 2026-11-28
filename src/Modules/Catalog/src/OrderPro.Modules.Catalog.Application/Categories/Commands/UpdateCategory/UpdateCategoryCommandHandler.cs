using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Categories.Commands.UpdateCategory;

internal sealed class UpdateCategoryCommandHandler(
    ICategoryRepository categoryRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateCategoryCommand>
{
    public async Task<Result> Handle(UpdateCategoryCommand request, CancellationToken cancellationToken)
    {
        Guid[] paymentMethodIds = IdentifierNormalizer.Normalize(request.PaymentMethodIds);
        Guid[] deliveryMethodIds = IdentifierNormalizer.Normalize(request.DeliveryMethodIds);
        string fingerprint = IdempotencyFingerprint.Compute(
            request.Id,
            request.Name,
            request.Slug,
            request.ParentId,
            request.ImagePath,
            request.SortOrder,
            request.TaxRateId,
            request.IsActive,
            string.Join(',', paymentMethodIds),
            string.Join(',', deliveryMethodIds),
            request.RowVersion);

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

        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, CategoryErrors.InvalidRowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure(rowVersion.Error);
        }

        Category? category = await categoryRepository.GetForUpdateAsync(request.Id, cancellationToken);
        if (category is null)
        {
            return Result.Failure(CategoryErrors.NotFound(request.Id));
        }

        if (request.ParentId.HasValue
            && !await categoryRepository.ExistsAsync(request.ParentId.Value, cancellationToken))
        {
            return Result.Failure(CategoryErrors.ParentNotFound);
        }

        IReadOnlySet<Guid> descendants = await categoryRepository.GetDescendantIdsAsync(
            category.Id,
            cancellationToken);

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
            cancellationToken);

        if (await categoryRepository.IsSlugTakenAsync(category.Slug, category.Id, cancellationToken))
        {
            return Result.Failure(CategoryErrors.SlugAlreadyExists);
        }

        receiptRepository.Insert(CatalogMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            category.Id,
            dateTimeProvider.UtcNow));

        categoryRepository.SetOriginalRowVersion(
            category,
            RowVersionParser.AlignWithLoaded(category.RowVersion, rowVersion.Value));

        return await unitOfWork.SaveAsync(
            CategoryErrors.ConcurrencyConflict,
            CategoryErrors.SlugAlreadyExists,
            cancellationToken);
    }
}
