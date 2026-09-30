using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;

public sealed record SearchCustomersQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor,
    Guid UserId) : IQuery<SearchCustomersResponse>;
