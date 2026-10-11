using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.Activation;

internal sealed class ProductActivationCommandHandler(
    IProductRepository productRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ProductActivationCommand>
{
    public async Task<Result> Handle(ProductActivationCommand request, CancellationToken cancellationToken)
    {
        Product? product = await productRepository.GetForUpdateAsync(request.Id, cancellationToken);
        if (product is null)
        {
            return Result.Failure(ProductErrors.NotFound(request.Id));
        }


        Result activation = product.SetActive(request.IsActive, dateTimeProvider.UtcNow);
        if (activation.IsFailure)
        {
            return activation;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
