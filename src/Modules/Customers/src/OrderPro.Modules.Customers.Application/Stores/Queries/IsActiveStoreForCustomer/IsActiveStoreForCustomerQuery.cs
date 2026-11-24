using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.IsActiveStoreForCustomer;

public sealed record IsActiveStoreForCustomerQuery(Guid CustomerId, Guid StoreId) : IQuery<bool>;
