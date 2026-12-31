using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Catalog;
using OrderPro.Modules.Pricing.PublicApi;

using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Queries;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts;

namespace OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;

internal partial interface ISalesLineQueryRepository : IQueryRepository
{
    Task<List<SalesLineProductRow>> GetSalesLineProductsAsync(GetSalesLineProductsQuery request, CancellationToken cancellationToken);
}
