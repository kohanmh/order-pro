using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.BulkArchiveProducts;

internal sealed class BulkArchiveProductsCommandHandler(
    IProductRepository productRepository,
    ICatalogMutationIdempotency idempotency,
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

        string fingerprint = IdempotencyFingerprint.Compute(
            "product-bulk-archive",
            string.Join(',', items.Select(item => item.Id).OrderBy(id => id)));
        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            idempotency,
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

        var loaded = new List<(Product Product, byte[] RowVersion)>();
        foreach (BulkArchiveProductItem item in items)
        {
            Result<byte[]> rowVersion = RowVersionParser.Parse(item.RowVersion, ProductErrors.InvalidRowVersion);
            if (rowVersion.IsFailure)
            {
                return Result.Failure(rowVersion.Error);
            }

            Product? product = await productRepository.GetAsync(item.Id, cancellationToken);
            if (product is null)
            {
                return Result.Failure(ProductErrors.NotFound(item.Id));
            }

            loaded.Add((product, rowVersion.Value));
        }

        DateTime now = dateTimeProvider.UtcNow;
        return await unitOfWork.SaveInTransactionAsync(
            () =>
            {
                foreach ((Product product, byte[] rowVersion) in loaded)
                {
                    productRepository.SetOriginalRowVersion(product, rowVersion);
                    product.Archive(now);
                }
                idempotency.StageCompleted(
                    request.IdempotencyKey.Trim(),
                    fingerprint,
                    loaded[0].Product.Id,
                    now);
            },
            ProductErrors.ConcurrencyConflict,
            ProductErrors.SlugAlreadyExists,
            cancellationToken);
    }
}
