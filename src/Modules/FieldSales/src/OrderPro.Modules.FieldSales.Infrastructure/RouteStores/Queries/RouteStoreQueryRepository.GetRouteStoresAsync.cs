using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Shared;

using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStores;
using OrderPro.Modules.FieldSales.Application.RouteStores;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.RouteStores.Queries;

internal sealed partial class RouteStoreQueryRepository
{
    public async Task<List<RouteStoreListRow>> GetRouteStoresAsync(GetRouteStoresQuery request, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                s.Id,
                s.Sequence,
                s.IsActive,
                s.StoreIsActive,
                s.RouteId,
                r.Name AS RouteName,
                s.StoreId,
                s.CustomerId
            FROM [fieldsales].RouteStores AS s
            LEFT JOIN [fieldsales].SalesRoutes AS r ON r.Id = s.RouteId
            WHERE (@RouteId IS NULL OR s.RouteId = @RouteId)
            ORDER BY s.Sequence, s.Id;
            """;

        var rows = (await executor.QueryAsync<RouteStoreListRow>(QueryConsistency.Eventual, "fieldsales.GetRouteStores.QueryAsync", sql,
            new { request.RouteId }, cancellationToken)).ToList();
        return rows;
    }
}
