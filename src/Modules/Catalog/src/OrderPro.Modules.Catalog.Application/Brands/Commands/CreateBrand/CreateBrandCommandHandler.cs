using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.CreateBrand;

internal sealed class CreateBrandCommandHandler(
    IBrandCommandRepository brandRepository,
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateBrandCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateBrandCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = CatalogIdempotency.Fingerprint(nameof(CreateBrandCommandHandler),
            request.Name,
            request.Slug,
            request.LatinName,
            request.ImagePath,
            request.Priority,
            request.IsActive,
            request.IsFavourite);

        Result<BusinessIdempotencyRequest> operation = CatalogIdempotency.CreateRequest(actor.GetActor(), request.IdempotencyKey, fingerprint);
        if (operation.IsFailure)
        {
            return Result.Failure<Guid>(operation.Error);
        }

        string? tempSource = null;

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation.Value, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation is { Status: BusinessIdempotencyStatus.Replay, ResourceId: Guid resourceId }
                    ? Result.Success(resourceId)
                    : Result.Failure<Guid>(CatalogErrors.IdempotencyConflict);
            }

            Result<BrandImagePlan> imagePlan = await BrandImagePlanner.PlanAsync(
                storage,
                request.ImagePath,
                token);
            if (imagePlan.IsFailure)
            {
                return Result.Failure<Guid>(imagePlan.Error);
            }

            var brand = Brand.Create(
                request.Name,
                request.Slug,
                dateTimeProvider.UtcNow,
                request.LatinName,
                imagePlan.Value.LogicalPath,
                request.Priority,
                request.IsFavourite);

            brand.Update(
                request.Name,
                request.Slug,
                request.LatinName,
                imagePlan.Value.LogicalPath,
                request.Priority,
                request.IsActive,
                request.IsFavourite);

            if (await brandRepository.IsSlugTakenAsync(brand.Slug, null, token))
            {
                return Result.Failure<Guid>(BrandErrors.SlugAlreadyExists);
            }

            brandRepository.Add(brand);
            tempSource = imagePlan.Value.TempSource;
            idempotency.Complete(reservation, brand.Id, dateTimeProvider.UtcNow);

            return Result.Success(brand.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            BrandErrors.ConcurrencyConflict, BrandErrors.SlugAlreadyExists, cancellationToken);

        if (result.IsFailure)
        {
            return Result.Failure<Guid>(result.Error);
        }

        if (tempSource is not null)
        {
            await storage.MoveAsync(tempSource, StorageFolderKeys.Brand, cancellationToken);
        }

        return (Result<Guid>)result;
    }
}
