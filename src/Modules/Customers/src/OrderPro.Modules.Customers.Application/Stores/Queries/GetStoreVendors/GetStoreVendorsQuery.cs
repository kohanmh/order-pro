using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendors;

public sealed record GetStoreVendorsQuery(
    int Page,
    int PageSize,
    Guid? StoreId = null,
    Guid? VendorId = null,
    string? SearchTerm = null)
    : IQuery<PaginatedResult<StoreVendorResponse>>;