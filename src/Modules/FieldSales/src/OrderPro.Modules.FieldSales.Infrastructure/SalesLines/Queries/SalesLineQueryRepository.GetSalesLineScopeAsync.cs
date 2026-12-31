using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.Visitors;

using OrderPro.Modules.FieldSales.Application.SalesLineScope.Queries.Get;
using OrderPro.Modules.FieldSales.Application.SalesLineScope;
using OrderPro.Modules.FieldSales.Application.SalesLineScope.Queries;
using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesLines.Queries;

internal sealed partial class SalesLineQueryRepository
{
    public async Task<Guid[]> GetSalesLineScopeAsync(Guid salesLineId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT DISTINCT p.ProductId
            FROM [fieldsales].SalesLineProducts AS p
            WHERE p.SalesLineId = @SalesLineId;
            """;

        Guid[] products = (await executor.QueryAsync<Guid>(QueryConsistency.Strong, "fieldsales.GetSalesLineScope.QueryAsync", sql, new { SalesLineId = salesLineId }, cancellationToken)).ToArray();
        return products;
    }
}
