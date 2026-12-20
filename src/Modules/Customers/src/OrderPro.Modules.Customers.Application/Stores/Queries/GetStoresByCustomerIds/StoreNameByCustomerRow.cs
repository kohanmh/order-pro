using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByCustomerIds;

internal sealed record StoreNameByCustomerRow(Guid CustomerId, Guid Id, string Name);
