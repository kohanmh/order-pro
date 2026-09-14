using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStore;

public sealed record GetStoreQuery(Guid StoreId) : IQuery<StoreResponse>;
