using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomersByIds;

public sealed record CustomerNameResponse(Guid Id, string Name);

public sealed record GetCustomersByIdsQuery(IReadOnlyList<Guid> Ids) : IQuery<IReadOnlyList<CustomerNameResponse>>;
