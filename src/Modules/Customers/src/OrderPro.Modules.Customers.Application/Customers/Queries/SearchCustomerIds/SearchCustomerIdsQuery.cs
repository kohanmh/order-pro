using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomerIds;

public sealed record SearchCustomerIdsQuery(string SearchTerm) : IQuery<IReadOnlyList<Guid>>;
