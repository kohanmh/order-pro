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
using OrderPro.Modules.Catalog.Application.Homepage;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.CreateHomepageSection;

internal sealed class CreateHomepageSectionCommandHandler(
    IHomepageSectionCommandRepository homepageSectionRepository,
    IProductCommandRepository productRepository,
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateHomepageSectionCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateHomepageSectionCommand request, CancellationToken cancellationToken)
    {
        Guid[] productIds = IdentifierNormalizer.DistinctPreserve(request.ProductIds);
        Guid[] customerIds = IdentifierNormalizer.Normalize(request.CustomerIds);
        Guid[] customerCategoryIds = IdentifierNormalizer.Normalize(request.CustomerCategoryIds);
        Guid[] storeCategoryIds = IdentifierNormalizer.Normalize(request.StoreCategoryIds);

        string fingerprint = CatalogIdempotency.Fingerprint(nameof(CreateHomepageSectionCommandHandler),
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
            storeCategoryIds);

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

            if (!Enum.TryParse(request.DisplayType, true, out HomepageDisplayType displayType))
            {
                return Result.Failure<Guid>(HomepageSectionErrors.InvalidDisplayType);
            }

            if (productIds.Length > 0 && !await productRepository.AreAllActiveAsync(productIds, token))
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
            homepageSectionRepository.Add(section);
            idempotency.Complete(reservation, section.Id, dateTimeProvider.UtcNow);

            return Result.Success(section.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            HomepageSectionErrors.ConcurrencyConflict, HomepageSectionErrors.ConcurrencyConflict, cancellationToken);

        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}
