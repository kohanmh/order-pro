using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.CanAccessStoreOrderHistory;

public sealed record CanAccessStoreOrderHistoryQuery(Guid UserId, Guid CustomerId, Guid StoreId) : IQuery<bool>;
