using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;

public sealed record SearchStoresQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor,
    Guid UserId,
    Guid? CustomerId) : IQuery<SearchStoresResponse>;
