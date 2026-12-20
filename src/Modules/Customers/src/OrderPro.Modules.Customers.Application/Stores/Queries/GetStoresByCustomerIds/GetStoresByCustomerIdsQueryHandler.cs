using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByCustomerIds;

internal sealed class GetStoresByCustomerIdsQueryHandler(IStoreQueryRepository repository)
    : IQueryHandler<GetStoresByCustomerIdsQuery, IReadOnlyList<CustomerStoresResponse>>
{
    public async Task<Result<IReadOnlyList<CustomerStoresResponse>>> Handle(
        GetStoresByCustomerIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] customerIds = request.CustomerIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .Take(250)
            .ToArray();

        if (customerIds.Length == 0)
        {
            return Array.Empty<CustomerStoresResponse>();
        }

        IReadOnlyList<StoreNameByCustomerRow> rows = await repository.GetStoresByCustomerIdsAsync(customerIds, cancellationToken);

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
            .Select(id => new CustomerStoresResponse(id, storesByCustomer[id]))
            .ToArray();
    }
}
