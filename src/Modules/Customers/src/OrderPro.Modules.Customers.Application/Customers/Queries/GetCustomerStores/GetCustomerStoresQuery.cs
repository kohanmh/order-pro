using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerStores;

public sealed record GetCustomerStoresQuery(Guid CustomerId, string SearchTerm = "")
    : IQuery<IReadOnlyList<CustomerStoreResponse>>;

public sealed record CustomerStoreResponse(
    Guid Id,
    Guid CustomerId,
    string Name,
    string Code,
    string Phone,
    bool IsActive,
    int BranchCount);
