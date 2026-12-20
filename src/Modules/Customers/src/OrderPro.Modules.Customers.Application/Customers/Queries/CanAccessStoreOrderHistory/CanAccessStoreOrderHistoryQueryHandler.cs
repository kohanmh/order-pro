using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.CanAccessStoreOrderHistory;

internal sealed class CanAccessStoreOrderHistoryQueryHandler(IAccessQueryRepository repository)
    : IQueryHandler<CanAccessStoreOrderHistoryQuery, bool>
{
    public async Task<Result<bool>> Handle(CanAccessStoreOrderHistoryQuery request, CancellationToken cancellationToken)
    {
        return request.UserId != Guid.Empty
            && await repository.CanAccessStoreOrderHistoryAsync(request.UserId, request.CustomerId, request.StoreId, cancellationToken);
    }
}
