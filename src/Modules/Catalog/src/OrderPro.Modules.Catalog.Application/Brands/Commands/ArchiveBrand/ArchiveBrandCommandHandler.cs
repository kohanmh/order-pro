using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.ArchiveBrand;

internal sealed class ArchiveBrandCommandHandler(
    IBrandCommandRepository brandRepository,
    IBusinessIdempotency<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveBrandCommand>
{
    public async Task<Result> Handle(ArchiveBrandCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<CatalogWriteModule, Result>> operation = CatalogOperations.ArchiveBrand(request, actor);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }

        async Task<Result> StageAsync(IIdempotencyReservationScope<CatalogWriteModule> receipt, CancellationToken token)
        {
            Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, BrandErrors.InvalidRowVersion);
            if (rowVersion.IsFailure)
            {
                return Result.Failure(rowVersion.Error);
            }

            Brand? brand = await brandRepository.GetByIdAsync(request.Id, token);
            if (brand is null)
            {
                return Result.Failure(BrandErrors.NotFound(request.Id));
            }

            brandRepository.SetOriginalRowVersion(brand, rowVersion.Value);
            brand.Archive();
            receipt.SetResourceReference(brand.Id);
            receipt.SetCompletionTime(dateTimeProvider.UtcNow);

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            token => idempotency.ExecuteAsync(operation.Value, StageAsync, token),
            BrandErrors.ConcurrencyConflict, BrandErrors.SlugAlreadyExists, cancellationToken);

        return result;
    }
}
