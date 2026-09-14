using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetCustomerStores;

public sealed record GetCustomerStoresQuery(Guid CustomerId) : IQuery<IReadOnlyList<StoreItemResponse>>;
