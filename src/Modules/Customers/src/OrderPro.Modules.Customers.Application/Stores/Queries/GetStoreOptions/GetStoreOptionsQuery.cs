using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreOptions;

public sealed record GetStoreOptionsQuery() : IQuery<IReadOnlyList<StoreOptionResponse>>;

public sealed record StoreOptionResponse(Guid Id, Guid CustomerId, string Name, string Code, bool IsActive);
