using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Homepage;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.CreateHomepageSection;

internal sealed class CreateHomepageSectionCommandHandler(
    IHomepageSectionRepository homepageSectionRepository,
    IProductRepository productRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateHomepageSectionCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateHomepageSectionCommand request, CancellationToken cancellationToken)
    {
        Guid[] productIds = IdentifierNormalizer.DistinctPreserve(request.ProductIds);
        Guid[] customerIds = IdentifierNormalizer.Normalize(request.CustomerIds);
        Guid[] customerCategoryIds = IdentifierNormalizer.Normalize(request.CustomerCategoryIds);
        Guid[] storeCategoryIds = IdentifierNormalizer.Normalize(request.StoreCategoryIds);

        string fingerprint = IdempotencyFingerprint.Compute(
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
            string.Join(',', storeCategoryIds));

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

        if (!Enum.TryParse(request.DisplayType, true, out HomepageDisplayType displayType))
        {
            return Result.Failure<Guid>(HomepageSectionErrors.InvalidDisplayType);
        }

        if (productIds.Length > 0 && !await productRepository.AreAllActiveAsync(productIds, cancellationToken))
        {
            return Result.Failure<Guid>(ProductErrors.InvalidProductIds);
        }

        Result<HomepageSection> created = HomepageSection.Create(
            request.Title,
            displayType,
            request.MaxProducts,
            dateTimeProvider.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        HomepageSection section = created.Value;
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
            return Result.Failure<Guid>(updated.Error);
        }

        HomepageSectionComposer.ApplyCollections(section, productIds, customerIds, customerCategoryIds, storeCategoryIds);
        homepageSectionRepository.Insert(section);
        receiptRepository.Insert(CatalogMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            section.Id,
            dateTimeProvider.UtcNow));

        Result saveResult = await unitOfWork.SaveAsync(
            HomepageSectionErrors.ConcurrencyConflict,
            HomepageSectionErrors.ConcurrencyConflict,
            cancellationToken);

        return saveResult.IsFailure ? Result.Failure<Guid>(saveResult.Error) : section.Id;
    }
}
