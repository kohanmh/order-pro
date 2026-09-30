using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByIds;

public sealed record StoreNameResponse(Guid Id, string Name);

public sealed record GetStoresByIdsQuery(IReadOnlyList<Guid> Ids) : IQuery<IReadOnlyList<StoreNameResponse>>;
