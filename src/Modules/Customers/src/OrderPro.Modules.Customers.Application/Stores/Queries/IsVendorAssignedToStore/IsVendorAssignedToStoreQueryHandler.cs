using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Stores.Queries.Vendors;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.IsVendorAssignedToStore;

internal sealed class IsVendorAssignedToStoreQueryHandler(IStoreVendorQueryRepository repository)
    : IQueryHandler<IsVendorAssignedToStoreQuery, bool>
{
    public async Task<Result<bool>> Handle(
        IsVendorAssignedToStoreQuery request,
        CancellationToken cancellationToken)
    {
        if (request.StoreId == Guid.Empty || request.VendorId == Guid.Empty)
        {
            return false;
        }

        return await repository.IsVendorAssignedToStoreAsync(request.StoreId, request.VendorId, cancellationToken);
    }
}
