using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleCustomers;

public sealed record GetAccessibleCustomersQuery(Guid UserId) : IQuery<IReadOnlyList<AccessibleCustomerResponse>>;

public sealed record AccessibleCustomerResponse(
    Guid Id,
    string Name,
    string Code,
    string EconomicCode,
    string Phone,
    string Address);
