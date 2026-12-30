using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.UpdateGlobalProductImage;

internal sealed class UpdateGlobalProductImageCommandHandler(
    IProductCommandRepository productRepository,
    IProductImageCommandRepository productImageRepository,
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateGlobalProductImageCommand>
{
    public async Task<Result> Handle(UpdateGlobalProductImageCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = CatalogIdempotency.Fingerprint(nameof(UpdateGlobalProductImageCommandHandler),
            request.Id,
            request.ProductId,
            request.ImagePath,
            request.AltText,
            request.IsPrimary,
            request.SortOrder,
            request.RowVersion);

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

            Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, ProductImageErrors.InvalidRowVersion);
            if (rowVersion.IsFailure)
            {
                return Result.Failure(rowVersion.Error);
            }

            ProductImage? image = await productImageRepository.GetByIdAsync(request.Id, token);
            if (image is null)
            {
                return Result.Failure(ProductImageErrors.NotFound(request.Id));
            }

            if (!await productRepository.ExistsAsync(request.ProductId, token))
            {
                return Result.Failure(ProductErrors.NotFound(request.ProductId));
            }

            productImageRepository.SetOriginalRowVersion(image, rowVersion.Value);

            Result updateProduct = image.UpdateProduct(request.ProductId);
            if (updateProduct.IsFailure)
            {
                return updateProduct;
            }

            image.Update(request.ImagePath, request.AltText, request.IsPrimary, request.SortOrder);

            idempotency.Complete(reservation, image.Id, dateTimeProvider.UtcNow);

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            ProductImageErrors.ConcurrencyConflict, ProductImageErrors.ProductRequired, cancellationToken);

        return result;
    }
}
