using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.DeactivateMyStore;

internal sealed class DeactivateMyStoreCommandHandler(
    ICustomerRepository customers,
    IStoreRepository stores,
    ICustomerAccessRepository access,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<DeactivateMyStoreCommand>
{
    public Task<Result> Handle(DeactivateMyStoreCommand request, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteRegistrationAsync(async ct =>
        {
            await customers.LockAsync(request.CustomerId, ct);
            unitOfWork.ClearChanges();
            if (!await access.IsMemberAsync(request.UserId, request.CustomerId, ct))
            {
                return Result.Failure(StoreErrors.NotFound(request.StoreId));
            }

            Store? store = await stores.GetAsync(request.StoreId, ct);
            if (store is null || store.CustomerId != request.CustomerId)
            {
                return Result.Failure(StoreErrors.NotFound(request.StoreId));
            }

            IReadOnlyList<Guid> grants = await access.GetStoreGrantIdsAsync(request.UserId, request.CustomerId, ct);
            if (grants.Count > 0 && !grants.Contains(store.Id))
            {
                return Result.Failure(StoreErrors.NotFound(request.StoreId));
            }

            return store.SetActive(false, clock.UtcNow);
        }, StoreErrors.ConcurrencyConflict, cancellationToken);
}
