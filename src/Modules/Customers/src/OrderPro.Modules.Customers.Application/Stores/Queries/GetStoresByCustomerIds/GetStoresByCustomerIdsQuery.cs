using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByCustomerIds;

public sealed record GetStoresByCustomerIdsQuery(IReadOnlyList<Guid> CustomerIds)
    : IQuery<IReadOnlyList<CustomerStoresResponse>>;

public sealed record CustomerStoresResponse(
    Guid CustomerId,
    IReadOnlyList<CustomerStoreItemResponse> Stores);

public sealed record CustomerStoreItemResponse(Guid Id, string Name);
