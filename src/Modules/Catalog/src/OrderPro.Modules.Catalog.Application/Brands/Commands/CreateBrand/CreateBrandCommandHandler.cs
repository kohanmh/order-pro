using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Receipts;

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
            request.ImageFileName,
            request.ImageContent?.Length,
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

        Result<string?> imagePath = await StoreImageAsync(request, cancellationToken);
        if (imagePath.IsFailure)
        {
            return Result.Failure<Guid>(imagePath.Error);
        }

        var brand = Brand.Create(
            request.Name,
            request.Slug,
            dateTimeProvider.UtcNow,
            request.LatinName,
            imagePath.Value,
            request.Priority,
            request.IsFavourite);

        brand.Update(
            request.Name,
            request.Slug,
            request.LatinName,
            imagePath.Value,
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

        Result saveResult = await unitOfWork.SaveAsync(BrandErrors.ConcurrencyConflict, BrandErrors.SlugAlreadyExists, cancellationToken);

        return saveResult.IsFailure ? Result.Failure<Guid>(saveResult.Error) : brand.Id;
    }

    private async Task<Result<string?>> StoreImageAsync(CreateBrandCommand request, CancellationToken cancellationToken)
    {
        if (request.ImageContent is not { Length: > 0 })
        {
            return (string?)null;
        }

        Result validation = CatalogImagePolicy.Validate(request.ImageContent);
        if (validation.IsFailure)
        {
            return Result.Failure<string?>(validation.Error);
        }

        string extension = CatalogImagePolicy.DetectExtension(request.ImageContent)!;

        string fileName = Path.GetFileName((request.ImageFileName ?? string.Empty).Trim());

        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = $"brand{extension}";
        }
        else if (string.IsNullOrWhiteSpace(Path.GetExtension(fileName)))
        {
            fileName += extension;
        }

        await using var stream = new MemoryStream(request.ImageContent, writable: false);
        FileUploadResult uploaded = await storage.UploadAsync(
            StorageFolderKeys.Brand,
            stream,
            fileName,
            string.IsNullOrWhiteSpace(request.ImageContentType) ? "application/octet-stream" : request.ImageContentType,
            cancellationToken);

        return uploaded.RelativePath;
    }
}
