using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.IsActiveStoreForCustomer;

internal sealed class IsActiveStoreForCustomerQueryHandler(IStoreQueryRepository repository)
    : IQueryHandler<IsActiveStoreForCustomerQuery, bool>
{
    public async Task<Result<bool>> Handle(
        IsActiveStoreForCustomerQuery request,
        CancellationToken cancellationToken)
    {
        if (request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return false;
        }

        return await repository.IsActiveStoreForCustomerAsync(request.CustomerId, request.StoreId, cancellationToken);
    }
}
