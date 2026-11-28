using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.CreateBrand;

internal sealed class CreateBrandCommandHandler(
    IBrandRepository brandRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateBrandCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateBrandCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.Name,
            request.Slug,
            request.LatinName,
            request.ImagePath,
            request.Priority,
            request.IsActive,
            request.IsFavourite);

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

        Result<BrandImagePlan> imagePlan = await BrandImagePlanner.PlanAsync(
            storage,
            request.ImagePath,
            cancellationToken);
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

        if (await brandRepository.IsSlugTakenAsync(brand.Slug, null, cancellationToken))
        {
            return Result.Failure<Guid>(BrandErrors.SlugAlreadyExists);
        }

        brandRepository.Insert(brand);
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
            return Result.Failure<Guid>(saveResult.Error);
        }

        if (imagePlan.Value.TempSource is not null)
        {
            await storage.MoveAsync(imagePlan.Value.TempSource, StorageFolderKeys.Brand, cancellationToken);
        }

        return brand.Id;
    }
}
