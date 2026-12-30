using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.BulkArchiveProducts;

internal sealed class BulkArchiveProductsCommandHandler(
    IProductCommandRepository productRepository,
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<BulkArchiveProductsCommand>
{
    public async Task<Result> Handle(BulkArchiveProductsCommand request, CancellationToken cancellationToken)
    {
        BulkArchiveProductItem[] items = request.Items
            .Where(item => item.Id != Guid.Empty)
            .DistinctBy(item => item.Id)
            .ToArray();
        if (items.Length == 0)
        {
            return Result.Failure(ProductErrors.EmptySelection);
        }

        string fingerprint = CatalogIdempotency.Fingerprint(nameof(BulkArchiveProductsCommandHandler),
            "product-bulk-archive",
            string.Join(',', items.Select(item => item.Id).OrderBy(id => id)));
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

            var loaded = new List<(Product Product, byte[] RowVersion)>();
            foreach (BulkArchiveProductItem item in items)
            {
                Result<byte[]> rowVersion = RowVersionParser.Parse(item.RowVersion, ProductErrors.InvalidRowVersion);
                if (rowVersion.IsFailure)
                {
                    return Result.Failure(rowVersion.Error);
                }

                Product? product = await productRepository.GetByIdAsync(item.Id, token);
                if (product is null)
                {
                    return Result.Failure(ProductErrors.NotFound(item.Id));
                }

                loaded.Add((product, rowVersion.Value));
            }

            DateTime now = dateTimeProvider.UtcNow;
            foreach ((Product product, byte[] rowVersion) in loaded)
            {
                productRepository.SetOriginalRowVersion(product, rowVersion);
                product.Archive(now);
            }
            idempotency.Complete(reservation, loaded[0].Product.Id, now);

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            ProductErrors.ConcurrencyConflict, ProductErrors.SlugAlreadyExists, cancellationToken);

        return result;
    }
}
