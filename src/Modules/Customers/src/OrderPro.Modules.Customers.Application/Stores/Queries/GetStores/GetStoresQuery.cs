using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;

public sealed record GetStoresQuery(
    int Page,
    int PageSize,
    Guid? CustomerId,
    string SearchTerm = "") : IQuery<PaginatedResult<StoreItemResponse>>;
