using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;

using OrderPro.Modules.FieldSales.Application.SalesLines;

namespace OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;

internal partial interface ISalesLineQueryRepository : IQueryRepository
{
    Task<(int TotalCount, List<SalesLineMapper.SalesLineRow> Rows)> GetSalesLinesAsync(int page, int pageSize, string? search, IReadOnlyList<Guid> matchingBranchIds, Guid? vendorBranchId, bool? isActive, CancellationToken cancellationToken);
}
