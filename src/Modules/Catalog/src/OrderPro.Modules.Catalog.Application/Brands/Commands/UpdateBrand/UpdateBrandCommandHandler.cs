using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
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
    IBusinessIdempotency<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateBrandCommand>
{
    public async Task<Result> Handle(UpdateBrandCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<CatalogWriteModule, Result>> operation = CatalogOperations.UpdateBrand(request, actor);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }

        string? tempSource = null;

        async Task<Result> StageAsync(IIdempotencyReservationScope<CatalogWriteModule> receipt, CancellationToken token)
        {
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

            receipt.SetResourceReference(brand.Id);
            receipt.SetCompletionTime(dateTimeProvider.UtcNow);

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            token => idempotency.ExecuteAsync(operation.Value, StageAsync, token),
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
