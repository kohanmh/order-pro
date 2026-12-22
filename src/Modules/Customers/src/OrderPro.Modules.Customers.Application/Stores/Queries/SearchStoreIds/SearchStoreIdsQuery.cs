using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.SearchStoreIds;

public sealed record SearchStoreIdsQuery(string SearchTerm) : IQuery<IReadOnlyList<Guid>>;
