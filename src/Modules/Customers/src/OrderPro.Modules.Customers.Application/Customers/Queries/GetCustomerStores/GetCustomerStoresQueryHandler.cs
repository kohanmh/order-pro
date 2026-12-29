using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Application.Stores.Queries;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerStores;

internal sealed class GetCustomerStoresQueryHandler(IStoreQueryRepository repository)
    : IQueryHandler<GetCustomerStoresQuery, IReadOnlyList<CustomerStoreResponse>>
{
    public async Task<Result<IReadOnlyList<CustomerStoreResponse>>> Handle(
        GetCustomerStoresQuery request,
        CancellationToken cancellationToken)
    {

        bool exists = await repository.ExistsForCustomerLookupAsync(request.CustomerId, cancellationToken);
        if (!exists)
        {
            return Result.Failure<IReadOnlyList<CustomerStoreResponse>>(CustomerErrors.NotFound(request.CustomerId));
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        IReadOnlyList<CustomerStoreResponse> stores = await repository.GetCustomerStoresAsync(request.CustomerId, term.Length == 0 ? null : term, cancellationToken);

        return Result.Success(stores);
    }
}
