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

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.CreateGlobalProductImage;

internal sealed class CreateGlobalProductImageCommandHandler(
    IProductCommandRepository productRepository,
    IProductImageCommandRepository productImageRepository,
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateGlobalProductImageCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateGlobalProductImageCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = CatalogIdempotency.Fingerprint(nameof(CreateGlobalProductImageCommandHandler),
            request.ProductId,
            request.ImagePath,
            request.AltText,
            request.IsPrimary,
            request.SortOrder);

        Result<BusinessIdempotencyRequest> operation = CatalogIdempotency.CreateRequest(actor.GetActor(), request.IdempotencyKey, fingerprint);
        if (operation.IsFailure)
        {
            return Result.Failure<Guid>(operation.Error);
        }

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation.Value, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation is { Status: BusinessIdempotencyStatus.Replay, ResourceId: Guid resourceId }
                    ? Result.Success(resourceId)
                    : Result.Failure<Guid>(CatalogErrors.IdempotencyConflict);
            }

            if (!await productRepository.ExistsAsync(request.ProductId, token))
            {
                return Result.Failure<Guid>(ProductErrors.NotFound(request.ProductId));
            }

            var image = ProductImage.Create(
                request.ProductId,
                request.ImagePath,
                request.AltText,
                request.IsPrimary,
                request.SortOrder);

            productImageRepository.Add(image);
            idempotency.Complete(reservation, image.Id, dateTimeProvider.UtcNow);

            return Result.Success(image.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            ProductImageErrors.ConcurrencyConflict, ProductImageErrors.ProductRequired, cancellationToken);

        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}
