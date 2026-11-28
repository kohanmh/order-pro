using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.UpdateHomepageSection;

internal sealed class UpdateHomepageSectionCommandHandler(
    IHomepageSectionRepository homepageSectionRepository,
    IProductRepository productRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateHomepageSectionCommand>
{
    public async Task<Result> Handle(UpdateHomepageSectionCommand request, CancellationToken cancellationToken)
    {
        Guid[] productIds = IdentifierNormalizer.DistinctPreserve(request.ProductIds);
        Guid[] customerIds = IdentifierNormalizer.Normalize(request.CustomerIds);
        Guid[] customerCategoryIds = IdentifierNormalizer.Normalize(request.CustomerCategoryIds);
        Guid[] storeCategoryIds = IdentifierNormalizer.Normalize(request.StoreCategoryIds);

        string fingerprint = IdempotencyFingerprint.Compute(
            request.Id,
            request.Title,
            request.DisplayType,
            request.MaxProducts,
            request.CategoryId,
            request.SortOrder,
            request.IsActive,
            request.StartsAtUtc,
            request.EndsAtUtc,
            string.Join(',', productIds),
            string.Join(',', customerIds),
            string.Join(',', customerCategoryIds),
            string.Join(',', storeCategoryIds),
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

        if (!Enum.TryParse(request.DisplayType, true, out HomepageDisplayType displayType))
        {
            return Result.Failure(HomepageSectionErrors.InvalidDisplayType);
        }

        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, HomepageSectionErrors.InvalidRowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure(rowVersion.Error);
        }

        if (productIds.Length > 0 && !await productRepository.AreAllActiveAsync(productIds, cancellationToken))
        {
            return Result.Failure(ProductErrors.InvalidProductIds);
        }

        HomepageSection? section = await homepageSectionRepository.GetForUpdateAsync(request.Id, cancellationToken);
        if (section is null)
        {
            return Result.Failure(HomepageSectionErrors.NotFound(request.Id));
        }

        Guid? categoryId = request.CategoryId is { } id && id != Guid.Empty ? id : null;
        Result updated = section.Update(
            request.Title,
            displayType,
            request.MaxProducts,
            categoryId,
            request.SortOrder,
            request.IsActive,
            request.StartsAtUtc,
            request.EndsAtUtc,
            dateTimeProvider.UtcNow);
        if (updated.IsFailure)
        {
            return updated;
        }

        await homepageSectionRepository.ReplaceProductsAsync(
            section.Id,
            productIds.Select((productId, index) => (productId, index)).ToArray(),
            cancellationToken);
        await homepageSectionRepository.ReplaceAudienceRestrictionsAsync(
            section.Id,
            customerIds,
            customerCategoryIds,
            storeCategoryIds,
            cancellationToken);

        homepageSectionRepository.SetOriginalRowVersion(
            section,
            RowVersionParser.AlignWithLoaded(section.RowVersion, rowVersion.Value));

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
