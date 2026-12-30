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

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.UpdateBrand;

internal sealed class UpdateBrandCommandHandler(
    IBrandCommandRepository brandRepository,
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateBrandCommand>
{
    public async Task<Result> Handle(UpdateBrandCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = CatalogIdempotency.Fingerprint(nameof(UpdateBrandCommandHandler),
            request.Id,
            request.Name,
            request.Slug,
            request.LatinName,
            request.ImagePath,
            request.Priority,
            request.IsActive,
            request.IsFavourite,
            request.RowVersion);

        Result<BusinessIdempotencyRequest> operation = CatalogIdempotency.CreateRequest(actor.GetActor(), request.IdempotencyKey, fingerprint);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }

        string? tempSource = null;

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation.Value, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation is { Status: BusinessIdempotencyStatus.Replay, ResourceId: not null }
                    ? Result.Success()
                    : Result.Failure(CatalogErrors.IdempotencyConflict);
            }

            byte[] rowVersion;
            try
            {
                rowVersion = Convert.FromBase64String(request.RowVersion);
            }
            catch (FormatException)
            {
                return Result.Failure(BrandErrors.InvalidRowVersion);
            }

            Brand? brand = await brandRepository.GetByIdAsync(request.Id, token);
            if (brand is null)
            {
                return Result.Failure(BrandErrors.NotFound(request.Id));
            }

            brandRepository.SetOriginalRowVersion(brand, rowVersion);

            string? logicalPath = brand.ImagePath;
            if (!BrandImagePlanner.SamePath(request.ImagePath, brand.ImagePath))
            {
                Result<BrandImagePlan> imagePlan = await BrandImagePlanner.PlanAsync(
                    storage,
                    request.ImagePath,
                    token);
                if (imagePlan.IsFailure)
                {
                    return Result.Failure(imagePlan.Error);
                }

                logicalPath = imagePlan.Value.LogicalPath;
                tempSource = imagePlan.Value.TempSource;
            }

            brand.Update(
                request.Name,
                request.Slug,
                request.LatinName,
                logicalPath,
                request.Priority,
                request.IsActive,
                request.IsFavourite);

            if (await brandRepository.IsSlugTakenAsync(brand.Slug, brand.Id, token))
            {
                return Result.Failure(BrandErrors.SlugAlreadyExists);
            }

            idempotency.Complete(reservation, brand.Id, dateTimeProvider.UtcNow);

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            BrandErrors.ConcurrencyConflict, BrandErrors.SlugAlreadyExists, cancellationToken);

        if (result.IsFailure)
        {
            return Result.Failure(result.Error);
        }

        if (tempSource is not null)
        {
            await storage.MoveAsync(tempSource, StorageFolderKeys.Brand, cancellationToken);
        }


        return result;
    }
}
