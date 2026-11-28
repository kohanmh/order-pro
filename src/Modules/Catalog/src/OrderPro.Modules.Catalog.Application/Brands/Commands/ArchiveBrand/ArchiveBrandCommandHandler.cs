using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.ArchiveBrand;

internal sealed class ArchiveBrandCommandHandler(
    IBrandRepository brandRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveBrandCommand>
{
    public async Task<Result> Handle(ArchiveBrandCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("brands", request.Id);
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

        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, BrandErrors.InvalidRowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure(rowVersion.Error);
        }

        Brand? brand = await brandRepository.GetAsync(request.Id, cancellationToken);
        if (brand is null)
        {
            return Result.Failure(BrandErrors.NotFound(request.Id));
        }

        brandRepository.SetOriginalRowVersion(brand, rowVersion.Value);
        brand.Archive();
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
