using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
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
    IBusinessIdempotency<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateBrandCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateBrandCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<CatalogWriteModule, Result<Guid>>> operation = CatalogOperations.CreateBrand(request, actor);
        if (operation.IsFailure)
        {
            return Result.Failure<Guid>(operation.Error);
        }

        string? tempSource = null;

        async Task<Result<Guid>> StageAsync(IIdempotencyReservationScope<CatalogWriteModule> receipt, CancellationToken token)
        {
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
            receipt.SetCompletionTime(dateTimeProvider.UtcNow);

            return Result.Success(brand.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            async token => await idempotency.ExecuteAsync(operation.Value, StageAsync, token),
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
