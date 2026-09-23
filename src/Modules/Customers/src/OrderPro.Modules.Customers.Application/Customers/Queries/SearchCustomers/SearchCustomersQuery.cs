using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;

public sealed record SearchCustomersQuery(
    string Term,
    int Limit = 20) : IQuery<IReadOnlyList<SearchCustomerResponse>>;
