using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.UpdateBrand;

internal sealed class UpdateBrandCommandHandler(
    IBrandRepository brandRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateBrandCommand>
{
    public async Task<Result> Handle(UpdateBrandCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.Id,
            request.Name,
            request.Slug,
            request.LatinName,
            request.ImagePath,
            request.Priority,
            request.IsActive,
            request.IsFavourite,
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

        byte[] rowVersion;
        try
        {
            rowVersion = Convert.FromBase64String(request.RowVersion);
        }
        catch (FormatException)
        {
            return Result.Failure(BrandErrors.InvalidRowVersion);
        }

        Brand? brand = await brandRepository.GetAsync(request.Id, cancellationToken);
        if (brand is null)
        {
            return Result.Failure(BrandErrors.NotFound(request.Id));
        }

        brandRepository.SetOriginalRowVersion(brand, rowVersion);

        string? logicalPath = brand.ImagePath;
        string? tempSource = null;
        if (!BrandImagePlanner.SamePath(request.ImagePath, brand.ImagePath))
        {
            Result<BrandImagePlan> imagePlan = await BrandImagePlanner.PlanAsync(
                storage,
                request.ImagePath,
                cancellationToken);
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

        if (await brandRepository.IsSlugTakenAsync(brand.Slug, brand.Id, cancellationToken))
        {
            return Result.Failure(BrandErrors.SlugAlreadyExists);
        }

        receiptRepository.Insert(CatalogMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            brand.Id,
            dateTimeProvider.UtcNow));

        Result saveResult = await unitOfWork.SaveAsync(
            BrandErrors.ConcurrencyConflict,
            BrandErrors.SlugAlreadyExists,
            cancellationToken);

        if (saveResult.IsFailure)
        {
            return saveResult;
        }

        if (tempSource is not null)
        {
            await storage.MoveAsync(tempSource, StorageFolderKeys.Brand, cancellationToken);
        }

        return Result.Success();
    }
}
