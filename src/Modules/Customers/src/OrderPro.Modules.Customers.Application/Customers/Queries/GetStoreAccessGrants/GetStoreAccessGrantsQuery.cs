using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetStoreAccessGrants;

public sealed record GetStoreAccessGrantsQuery(Guid UserId, string SearchTerm = "")
    : IQuery<StoreAccessGrantsResponse>;

public sealed record StoreAccessGrantsResponse(
    IReadOnlyList<StoreAccessGrantCustomerResponse> Customers,
    IReadOnlyList<StoreAccessGrantStoreResponse> Stores);

public sealed record StoreAccessGrantCustomerResponse(
    Guid? Id,
    Guid CustomerId,
    string CustomerName);

public sealed record StoreAccessGrantStoreResponse(
    Guid Id,
    Guid StoreId,
    string StoreName);
