using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.Modules.Catalog.Application.Products.Commands;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.Activation;

internal sealed class ProductActivationCommandHandler(
    IProductCommandRepository productRepository,
    IBusinessIdempotency<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IPricingQueryApi pricingApi,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ProductActivationCommand>
{
    public async Task<Result> Handle(ProductActivationCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<CatalogWriteModule, Result>> operation = CatalogOperations.ProductActivation(request, actor);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }

        async Task<Result> StageAsync(IIdempotencyReservationScope<CatalogWriteModule> receipt, CancellationToken token)
        {
            Product? product = await productRepository.GetForUpdateAsync(request.Id, token);
            if (product is null)
            {
                return Result.Failure(ProductErrors.NotFound(request.Id));
            }

            if (request.IsActive)
            {
                Result ownerAssignment = await ProductVendorValidation.EnsureActiveOwnerAsync(
                    product, pricingApi, token);
                if (ownerAssignment.IsFailure)
                {
                    return ownerAssignment;
                }
            }

            Result activation = product.SetActive(request.IsActive, dateTimeProvider.UtcNow);
            if (activation.IsFailure)
            {
                return activation;
            }

            receipt.SetResourceReference(product.Id);
            receipt.SetCompletionTime(dateTimeProvider.UtcNow);

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            token => idempotency.ExecuteAsync(operation.Value, StageAsync, token),
            ProductErrors.ConcurrencyConflict, CatalogErrors.IdempotencyConflict, cancellationToken);

        return result;
    }
}
