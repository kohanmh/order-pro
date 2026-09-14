using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Receipts;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.UpdateBrand;

internal sealed class UpdateBrandCommandHandler(
    IBrandRepository brandRepository,
    ICatalogMutationReceiptRepository receiptRepository,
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

        brand.Update(
            request.Name,
            request.Slug,
            request.LatinName,
            request.ImagePath,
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

        return await unitOfWork.SaveAsync(
            BrandErrors.ConcurrencyConflict,
            BrandErrors.SlugAlreadyExists,
            cancellationToken);
    }
}
