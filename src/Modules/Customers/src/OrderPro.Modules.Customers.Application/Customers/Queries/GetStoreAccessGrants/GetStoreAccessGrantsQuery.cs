using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetStoreAccessGrants;

public sealed record GetStoreAccessGrantsQuery(Guid UserId)
    : IQuery<IReadOnlyList<StoreAccessGrantCustomerResponse>>;

public sealed record StoreAccessGrantCustomerResponse(
    Guid Id,
    Guid CustomerId,
    string CustomerName,
    IReadOnlyList<StoreAccessGrantStoreResponse> Stores);

public sealed record StoreAccessGrantStoreResponse(Guid Id, string Name);
