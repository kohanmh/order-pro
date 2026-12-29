using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;

namespace OrderPro.Modules.FieldSales.Application.SalesLines;

public sealed record GetSalesLinesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    Guid? VendorBranchId = null,
    bool? IsActive = null) : IQuery<PaginatedResult<SalesLineResponse>>;
