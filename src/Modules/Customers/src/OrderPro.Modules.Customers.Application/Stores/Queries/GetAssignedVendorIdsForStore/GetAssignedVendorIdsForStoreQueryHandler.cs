using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Stores.Queries.Vendors;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetAssignedVendorIdsForStore;

internal sealed class GetAssignedVendorIdsForStoreQueryHandler(IStoreVendorQueryRepository repository)
    : IQueryHandler<GetAssignedVendorIdsForStoreQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetAssignedVendorIdsForStoreQuery request,
        CancellationToken cancellationToken)
    {
        if (request.StoreId == Guid.Empty)
        {
            return Array.Empty<Guid>();
        }

        IReadOnlyList<Guid> vendorIds =
        [
            .. await repository.GetAssignedVendorIdsForStoreAsync(request.StoreId, cancellationToken)
        ];

        return vendorIds.ToArray();
    }
}
