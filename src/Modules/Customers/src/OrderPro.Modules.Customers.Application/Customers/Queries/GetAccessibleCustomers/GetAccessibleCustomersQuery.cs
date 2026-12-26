using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleCustomers;

public sealed record GetAccessibleCustomersQuery(
    Guid UserId,
    string SearchTerm = "") : IQuery<IReadOnlyList<AccessibleCustomerResponse>>;
