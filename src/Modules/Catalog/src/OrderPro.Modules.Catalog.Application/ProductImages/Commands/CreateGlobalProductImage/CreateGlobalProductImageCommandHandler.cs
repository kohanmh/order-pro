using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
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
    IBusinessIdempotency<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateGlobalProductImageCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateGlobalProductImageCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<CatalogWriteModule, Result<Guid>>> operation = CatalogOperations.CreateGlobalProductImage(request, actor);
        if (operation.IsFailure)
        {
            return Result.Failure<Guid>(operation.Error);
        }

        async Task<Result<Guid>> StageAsync(IIdempotencyReservationScope<CatalogWriteModule> receipt, CancellationToken token)
        {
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
            receipt.SetCompletionTime(dateTimeProvider.UtcNow);

            return Result.Success(image.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            async token => await idempotency.ExecuteAsync(operation.Value, StageAsync, token),
            ProductImageErrors.ConcurrencyConflict, ProductImageErrors.ProductRequired, cancellationToken);

        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}
