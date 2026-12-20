using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;

internal sealed class GetAccessibleStoresQueryHandler(IAccessQueryRepository repository, IStoreDelegationScope delegation)
    : IQueryHandler<GetAccessibleStoresQuery, IReadOnlyList<AccessibleStoreResponse>>
{
    public Task<Result<IReadOnlyList<AccessibleStoreResponse>>> Handle(GetAccessibleStoresQuery request, CancellationToken cancellationToken) =>
        StoreOrderableAccess.ListAsync(repository, delegation, request, cancellationToken);
}
