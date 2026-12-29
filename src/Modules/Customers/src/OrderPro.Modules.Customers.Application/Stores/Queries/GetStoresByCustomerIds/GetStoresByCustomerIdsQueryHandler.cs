using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByCustomerIds;

internal sealed class GetStoresByCustomerIdsQueryHandler(IStoreQueryRepository repository, ICustomerSearchScope authorization)
    : IQueryHandler<GetStoresByCustomerIdsQuery, IReadOnlyList<CustomerStoresResponse>>
{
    public async Task<Result<IReadOnlyList<CustomerStoresResponse>>> Handle(
        GetStoresByCustomerIdsQuery request,
        CancellationToken cancellationToken)
    {
        Result<CustomerSearchScope?> access = await authorization.ResolveLookupAsync(request.CallerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CustomerStoresResponse>>(access.Error);
        }

        Guid[] customerIds = request.CustomerIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .Take(250)
            .ToArray();

        if (customerIds.Length == 0)
        {
            return Array.Empty<CustomerStoresResponse>();
        }

        IReadOnlyList<StoreNameByCustomerRow> rows = await repository.GetStoresByCustomerIdsAsync(customerIds, cancellationToken, access.Value);

        Dictionary<Guid, List<CustomerStoreItemResponse>> storesByCustomer = customerIds
            .ToDictionary(id => id, _ => new List<CustomerStoreItemResponse>());

        foreach (StoreNameByCustomerRow row in rows)
        {
            if (storesByCustomer.TryGetValue(row.CustomerId, out List<CustomerStoreItemResponse>? stores))
            {
                stores.Add(new CustomerStoreItemResponse(row.Id, row.Name));
            }
        }

        return customerIds
            .Where(id => access.Value is not { CanReadDirectory: false } || storesByCustomer[id].Count > 0)
            .Select(id => new CustomerStoresResponse(id, storesByCustomer[id]))
            .ToArray();
    }
}
