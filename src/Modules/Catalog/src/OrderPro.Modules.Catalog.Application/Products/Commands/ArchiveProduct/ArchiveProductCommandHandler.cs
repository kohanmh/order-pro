using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.ArchiveProduct;

internal sealed class ArchiveProductCommandHandler(
    IProductCommandRepository productRepository,
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveProductCommand>
{
    public async Task<Result> Handle(ArchiveProductCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = CatalogIdempotency.Fingerprint(nameof(ArchiveProductCommandHandler), "products", request.Id);
        Result<BusinessIdempotencyRequest> operation = CatalogIdempotency.CreateRequest(actor.GetActor(), request.IdempotencyKey, fingerprint);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation.Value, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation is { Status: BusinessIdempotencyStatus.Replay, ResourceId: not null }
                    ? Result.Success()
                    : Result.Failure(CatalogErrors.IdempotencyConflict);
            }

            Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, ProductErrors.InvalidRowVersion);
            if (rowVersion.IsFailure)
            {
                return Result.Failure(rowVersion.Error);
            }

            Product? product = await productRepository.GetByIdAsync(request.Id, token);
            if (product is null)
            {
                return Result.Failure(ProductErrors.NotFound(request.Id));
            }

            productRepository.SetOriginalRowVersion(product, rowVersion.Value);
            product.Archive(dateTimeProvider.UtcNow);
            idempotency.Complete(reservation, product.Id, dateTimeProvider.UtcNow);

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            ProductErrors.ConcurrencyConflict, ProductErrors.SlugAlreadyExists, cancellationToken);

        return result;
    }
}
