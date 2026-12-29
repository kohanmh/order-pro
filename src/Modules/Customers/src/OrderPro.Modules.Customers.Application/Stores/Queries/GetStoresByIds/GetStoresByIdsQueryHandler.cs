using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByIds;

internal sealed class GetStoresByIdsQueryHandler(IStoreQueryRepository repository, ICustomerSearchScope authorization)
    : IQueryHandler<GetStoresByIdsQuery, IReadOnlyList<StoreNameResponse>>
{
    public async Task<Result<IReadOnlyList<StoreNameResponse>>> Handle(
        GetStoresByIdsQuery request,
        CancellationToken cancellationToken)
    {
        Result<CustomerSearchScope?> access = await authorization.ResolveLookupAsync(request.CallerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<IReadOnlyList<StoreNameResponse>>(access.Error);
        }

        Guid[] ids = request.Ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Array.Empty<StoreNameResponse>();
        }

        IReadOnlyList<StoreNameResponse> rows = await repository.GetStoresByIdsAsync(ids, cancellationToken, access.Value);
        return Result.Success(rows);
    }
}
