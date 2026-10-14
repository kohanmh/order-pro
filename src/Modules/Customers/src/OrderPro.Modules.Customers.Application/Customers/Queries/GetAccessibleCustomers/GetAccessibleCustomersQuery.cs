using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleCustomers;

public sealed record GetAccessibleCustomersQuery(
    Guid UserId) : IQuery<IReadOnlyList<AccessibleCustomerResponse>>;
