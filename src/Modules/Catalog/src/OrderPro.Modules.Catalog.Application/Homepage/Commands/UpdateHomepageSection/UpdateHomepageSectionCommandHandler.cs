using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.UpdateHomepageSection;

internal sealed class UpdateHomepageSectionCommandHandler(
    IHomepageSectionCommandRepository homepageSectionRepository,
    IProductCommandRepository productRepository,
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateHomepageSectionCommand>
{
    public async Task<Result> Handle(UpdateHomepageSectionCommand request, CancellationToken cancellationToken)
    {
        Guid[] productIds = IdentifierNormalizer.DistinctPreserve(request.ProductIds);
        Guid[] customerIds = IdentifierNormalizer.Normalize(request.CustomerIds);
        Guid[] customerCategoryIds = IdentifierNormalizer.Normalize(request.CustomerCategoryIds);
        Guid[] storeCategoryIds = IdentifierNormalizer.Normalize(request.StoreCategoryIds);

        string fingerprint = CatalogIdempotency.Fingerprint(nameof(UpdateHomepageSectionCommandHandler),
            request.Id,
            request.Title,
            request.DisplayType,
            request.MaxProducts,
            request.CategoryId,
            request.SortOrder,
            request.IsActive,
            request.StartsAtUtc,
            request.EndsAtUtc,
            productIds,
            customerIds,
            customerCategoryIds,
            storeCategoryIds,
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

            if (!Enum.TryParse(request.DisplayType, true, out HomepageDisplayType displayType))
            {
                return Result.Failure(HomepageSectionErrors.InvalidDisplayType);
            }

            Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, HomepageSectionErrors.InvalidRowVersion);
            if (rowVersion.IsFailure)
            {
                return Result.Failure(rowVersion.Error);
            }

            if (productIds.Length > 0 && !await productRepository.AreAllActiveAsync(productIds, token))
            {
                return Result.Failure(ProductErrors.InvalidProductIds);
            }

            HomepageSection? section = await homepageSectionRepository.GetForUpdateAsync(request.Id, token);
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
                token);
            await homepageSectionRepository.ReplaceAudienceRestrictionsAsync(
                section.Id,
                customerIds,
                customerCategoryIds,
                storeCategoryIds,
                token);

            homepageSectionRepository.SetOriginalRowVersion(
                section,
                RowVersionParser.AlignWithLoaded(section.RowVersion, rowVersion.Value));

            idempotency.Complete(reservation, section.Id, dateTimeProvider.UtcNow);

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            HomepageSectionErrors.ConcurrencyConflict, HomepageSectionErrors.ConcurrencyConflict, cancellationToken);

        return result;
    }
}
