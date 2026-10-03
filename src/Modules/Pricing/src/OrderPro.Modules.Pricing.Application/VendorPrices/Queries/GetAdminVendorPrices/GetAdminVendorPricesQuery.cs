using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;

public sealed record GetAdminVendorPricesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<VendorPriceAdminResponse>>;