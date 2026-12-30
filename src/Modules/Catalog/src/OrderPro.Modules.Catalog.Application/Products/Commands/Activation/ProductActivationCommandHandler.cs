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
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IPricingQueryApi pricingApi,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ProductActivationCommand>
{
    public async Task<Result> Handle(ProductActivationCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = CatalogIdempotency.Fingerprint(nameof(ProductActivationCommandHandler),
            "product-activation",
            request.Id,
            request.IsActive);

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

            idempotency.Complete(reservation, product.Id, dateTimeProvider.UtcNow);

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            ProductErrors.ConcurrencyConflict, CatalogErrors.IdempotencyConflict, cancellationToken);

        return result;
    }
}
