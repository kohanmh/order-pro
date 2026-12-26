using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetMyStores;

public sealed record GetMyStoresQuery(Guid UserId, Guid CustomerId, string SearchTerm = "")
    : IQuery<IReadOnlyList<MyStoreResponse>>;
