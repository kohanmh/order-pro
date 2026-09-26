using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;

public sealed record SearchStoresQuery(Guid? CustomerId)
    : IQuery<IReadOnlyList<SearchStoreResponse>>;
