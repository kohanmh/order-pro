using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;

public sealed record GetAdminVendorPricesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    Guid? VendorId = null,
    Guid? BranchId = null,
    Guid? VendorProductId = null,
    Guid? CustomerId = null,
    Guid? StoreId = null,
    bool? IsActive = null,
    DateTime? ValidFromUtc = null,
    DateTime? ValidToUtc = null) : IQuery<PaginatedResult<VendorPriceAdminResponse>>;
