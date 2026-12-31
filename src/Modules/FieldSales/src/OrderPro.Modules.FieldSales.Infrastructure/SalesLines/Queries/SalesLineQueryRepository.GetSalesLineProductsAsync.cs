using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Catalog;
using OrderPro.Modules.Pricing.PublicApi;

using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Queries;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts;
using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesLines.Queries;

internal sealed partial class SalesLineQueryRepository
{
    public async Task<List<SalesLineProductRow>> GetSalesLineProductsAsync(GetSalesLineProductsQuery request, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (500) p.SalesLineId, p.ProductId
            FROM [fieldsales].SalesLineProducts AS p
            WHERE (@SalesLineId IS NULL OR p.SalesLineId = @SalesLineId)
            ORDER BY p.SalesLineId, p.ProductId;
            """;

        var rows = (await executor.QueryAsync<SalesLineProductRow>(QueryConsistency.Strong, "fieldsales.GetSalesLineProducts.QueryAsync", sql,
            new { request.SalesLineId }, cancellationToken)).ToList();
        return rows;
    }
}
