using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;

internal sealed class GetAccessibleStoresQueryHandler(IAccessQueryRepository repository)
    : IQueryHandler<GetAccessibleStoresQuery, IReadOnlyList<AccessibleStoreResponse>>
{
    public async Task<Result<IReadOnlyList<AccessibleStoreResponse>>> Handle(
        GetAccessibleStoresQuery request,
        CancellationToken cancellationToken)
    {

        IReadOnlyList<AccessibleStoreResponse> items = await repository.GetAccessibleStoresAsync(request.UserId, request.CustomerId, request.DelegatedStoreId, cancellationToken);

        return Result.Success(items);
    }
}
