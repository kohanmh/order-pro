using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;

internal sealed record StoreSearchRow(Guid Id, string Name, DateTime CreatedAt);
