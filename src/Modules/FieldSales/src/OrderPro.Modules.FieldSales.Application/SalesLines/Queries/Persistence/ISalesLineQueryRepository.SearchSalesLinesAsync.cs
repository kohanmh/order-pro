using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.SearchSalesLines;
using OrderPro.Modules.FieldSales.Application.SalesLines;
using OrderPro.Modules.FieldSales.Application.SalesLines.Queries;

namespace OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;

internal partial interface ISalesLineQueryRepository : IQueryRepository
{
    Task<List<SalesLineRow>> SearchSalesLinesAsync(SearchSalesLinesQuery request, string? search, SalesLineSearchCursor? cursor, int take, CancellationToken cancellationToken);
}
