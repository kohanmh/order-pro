using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.Activation;

internal sealed class StoreActivationCommandHandler(
    IStoreCommandRepository storeRepository,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork)
    : ICommandHandler<StoreActivationCommand>
{
    public async Task<Result> Handle(StoreActivationCommand request, CancellationToken cancellationToken)
    {
        Store? store = await storeRepository.GetByIdAsync(request.StoreId, cancellationToken);

        if (store is null)
        {
            return Result.Failure(StoreErrors.NotFound(request.StoreId));
        }

        Result activation = store.SetActive(request.IsActive, dateTimeProvider.UtcNow);

        if (activation.IsFailure)
        {
            return activation;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
