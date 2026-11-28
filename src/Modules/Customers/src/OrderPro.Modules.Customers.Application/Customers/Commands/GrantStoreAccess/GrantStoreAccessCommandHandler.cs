using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.GrantStoreAccess;

internal sealed class GrantStoreAccessCommandHandler(
    IStoreRepository storeRepository,
    ICustomerAccessRepository accessRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<GrantStoreAccessCommand>
{
    public async Task<Result> Handle(GrantStoreAccessCommand request, CancellationToken cancellationToken)
    {
        if (!await storeRepository.ExistsForCustomerAsync(request.StoreId, request.CustomerId, cancellationToken))
        {
            return Result.Failure(StoreErrors.NotFound(request.StoreId));
        }

        await accessRepository.GrantStoreAccessAsync(
            request.UserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
